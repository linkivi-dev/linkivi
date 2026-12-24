#!/usr/bin/python3
"""Essaie usr/lib/linkivi/bridge avec un faux Chromium et de faux wlr-randr et cec-ctl : aucun écran n'est nécessaire (ADR 0051)."""

import importlib.machinery
import importlib.util
import json
import os
import subprocess
import sys
import tempfile
import textwrap
import unittest
import unittest.mock

sys.dont_write_bytecode = True
BRIDGE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../package/usr/lib/linkivi/bridge")
loader = importlib.machinery.SourceFileLoader("bridge", BRIDGE)
spec = importlib.util.spec_from_loader("bridge", loader)
bridge = importlib.util.module_from_spec(spec)
loader.exec_module(bridge)

OUTPUTS = """HDMI-A-1 "Téléviseur"
  Enabled: yes
  Modes:
    3840x2160 px, 30.000000 Hz (preferred)
    1920x1080 px, 60.000000 Hz (current)
HDMI-A-2 "Autre"
  Enabled: no
  Modes:
    1280x720 px, 60.000000 Hz (preferred)
"""

# Un Chromium qui attache sa page, puis reçoit deux ordres : l'un d'un autre site, l'autre du player.
CHROMIUM = """
    import json, os
    def tell(message): os.write(4, json.dumps(message).encode() + b"\\0")
    def order(context, what): tell({"method": "Runtime.bindingCalled", "params": {"name": "linkiviShell", "payload": json.dumps(what), "executionContextId": context}})
    rest = b""
    while True:
        chunk = os.read(3, 65536)
        if not chunk: break
        *whole, rest = (rest + chunk).split(b"\\0")
        for message in map(json.loads, whole):
            print(message["method"], json.dumps(message["params"]), flush=True)
            result = {}
            if message["method"] == "Target.setAutoAttach":
                tell({"method": "Target.attachedToTarget", "params": {"sessionId": "s", "targetInfo": {"type": "page"}}})
            elif message["method"] == "Page.navigate":
                order(1, {"do": "restart"})
                order(2, {"do": "capture", "id": 7})
            elif message["method"] == "Page.captureScreenshot":
                result = {"data": "aW1hZ2U="}
            elif message["params"].get("contextId"):
                result = {"result": {"value": "https://autre.test" if message["params"]["contextId"] == 1 else "https://app.exemple.test"}}
            elif "linkiviShellAnswer" in message["params"].get("expression", ""):
                order(2, {"do": "restart"})
            tell({"id": message["id"], "result": result})
"""


class ScreenTest(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.mkdtemp()
        self.ran = []
        self.refused = ""
        bridge.run = self.run_fake
        bridge.glob.glob = lambda _: ["/dev/cec0"]
        bridge.time.sleep = lambda _: None

    def run_fake(self, *command):
        self.ran.append(" ".join(command))
        if self.refused and self.refused in self.ran[-1]:
            return None
        return OUTPUTS if command == ("wlr-randr",) else "\tPhysical Address           : 2.0.0.0\n"

    def randr(self):
        return [c for c in self.ran if c.startswith("wlr-randr --")]

    def test_the_television_then_the_output_go_off_and_come_back_in_the_same_mode(self):
        screen = bridge.Screen(self.folder)
        screen.turn(False)
        self.assertEqual(self.randr(), ["wlr-randr --output HDMI-A-1 --off"])
        self.assertLess(self.ran.index("cec-ctl -d /dev/cec0 --to 0 --standby"), self.ran.index("wlr-randr --output HDMI-A-1 --off"))
        self.ran.clear()
        screen.turn(False)
        self.assertEqual(self.ran, [])
        screen.turn(True)
        self.assertEqual(self.randr(), ["wlr-randr --output HDMI-A-1 --on --mode 1920x1080@60.000000Hz"])
        self.assertIn("cec-ctl -d /dev/cec0 --to 15 --active-source phys-addr=2.0.0.0", self.ran)
        self.ran.clear()
        screen.turn(True)
        self.assertEqual(self.ran, [])

    def test_a_restart_during_a_standby_leaves_the_television_off_until_the_page_wakes_it(self):
        bridge.Screen(self.folder).turn(False)
        self.ran.clear()
        after = bridge.Screen(self.folder)
        after.restore()
        self.assertEqual(self.ran, ["wlr-randr --output HDMI-A-1 --on --mode 1920x1080@60.000000Hz"])
        after.turn(True)
        self.assertIn("cec-ctl -d /dev/cec0 --to 0 --image-view-on", self.ran)

    def test_a_refused_mode_still_brings_the_output_back(self):
        screen = bridge.Screen(self.folder)
        screen.turn(False)
        self.refused = "--mode"
        screen.turn(True)
        self.assertEqual(self.randr()[-1], "wlr-randr --output HDMI-A-1 --on")


class ChannelTest(unittest.TestCase):
    def test_only_the_page_of_the_player_gives_orders(self):
        with tempfile.TemporaryDirectory() as folder:
            chromium = os.path.join(folder, "chromium")
            with open(chromium, "w", encoding="utf-8") as script:
                script.write(f"#!{sys.executable}\n" + textwrap.dedent(CHROMIUM))
            os.chmod(chromium, 0o755)
            done = subprocess.run(
                [sys.executable, BRIDGE, "https://app.exemple.test", chromium, "https://app.exemple.test/player"],
                env={**os.environ, "LINKIVI_DATA": folder}, capture_output=True, text=True, timeout=30, check=True)
        said = done.stdout
        self.assertIn('Page.navigate {"url": "https://app.exemple.test/player"}', said)
        # La relance demandée par l'autre site n'a rien fait : l'image a pu être prise et donnée ensuite.
        self.assertIn(json.dumps('window.linkiviShellAnswer?.(7, "aW1hZ2U=")'), said)
        self.assertEqual(said.count("relance demandée"), 1)


class UpdateTest(unittest.TestCase):
    """L'écran pose sa demande, puis dit à la page ce que « update » écrit."""

    def follow(self, states, folder):
        bridge.UPDATE_ASK, bridge.UPDATE_STATE = os.path.join(folder, "update-ask"), os.path.join(folder, "update-state")
        with open(bridge.UPDATE_STATE, "w", encoding="utf-8") as state:
            state.write("failed:download")
        os.utime(bridge.UPDATE_STATE, ns=(1, 1))
        clock = [0]

        def sleep(_):
            clock[0] += 1
            if states:
                with open(bridge.UPDATE_STATE, "w", encoding="utf-8") as state:
                    state.write(states.pop(0))
                os.utime(bridge.UPDATE_STATE, ns=(clock[0] * 10, clock[0] * 10))

        told = []
        page = bridge.Bridge("https://app.exemple.test", None, None, "")
        page._say_update = told.append
        with unittest.mock.patch.object(bridge.time, "sleep", sleep), unittest.mock.patch.object(bridge.time, "monotonic", lambda: clock[0]):
            page._update()
        return told, clock[0]

    def test_the_page_follows_the_update_and_an_old_failure_is_not_taken_for_a_new_one(self):
        with tempfile.TemporaryDirectory() as folder:
            told, _ = self.follow(["downloading:0", "downloading:0", "downloading:60", "installing", "failed:install"], folder)
            self.assertEqual(told, ["downloading:0", "downloading:60", "installing", "failed:install"])
            self.assertTrue(os.path.exists(bridge.UPDATE_ASK))

    def test_the_same_failure_again_is_told_again(self):
        with tempfile.TemporaryDirectory() as folder:
            self.assertEqual(self.follow(["failed:download"], folder)[0], ["failed:download"])

    def test_nothing_that_starts_within_a_minute_is_a_failure(self):
        with tempfile.TemporaryDirectory() as folder:
            told, waited = self.follow([], folder)
            self.assertEqual(told, ["failed:install"])
            self.assertLess(waited, 65)

    def test_a_download_that_stops_moving_is_a_failure(self):
        with tempfile.TemporaryDirectory() as folder:
            told, waited = self.follow(["downloading:0", "downloading:60"], folder)
            self.assertEqual(told, ["downloading:0", "downloading:60", "failed:download"])
            self.assertLess(waited, 610)


if __name__ == "__main__":
    unittest.main()
