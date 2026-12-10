// Réglages cachés (players.md, règles 25 et 26) : le code des réglages, puis État, Actions, Autorisations, Serveur.
"use strict";
(function () {
  var tv = LinkiviTv, app = tv.app;
  var info = JSON.parse(app.info());
  var typed = "";
  tv.translate();

  function element(id) { return document.getElementById(id); }

  function showSettings() {
    element("pin").hidden = true;
    element("settings").hidden = false;
    fillState();
    element("autostart").className = "pill " + (info.autostart ? "ok" : "bad");
    element("autostart").textContent = tv.text(info.autostart ? "granted" : "not_granted");
    element("server-url").value = info.server;
    document.querySelector(".tab").focus();
    select("state");
    app.act("check-update");
    showUpdate();
    window.setInterval(showUpdate, 1000);
  }

  // Mise à jour hors Google Play (règle 27 bis) : la ligne n'apparaît que si Linkivi sert une version plus récente.
  function showUpdate() {
    var update = JSON.parse(app.update());
    var parts = update.state.split(":");
    var line = parts[0] === "downloading" ? tv.text("update_downloading", update.available, parts[1])
      : parts[0] === "confirm" ? tv.text("update_confirm")
      : parts[0] === "permission" ? tv.text("update_permission")
      : parts[0] === "failed" ? tv.text("update_failed", parts.slice(1).join(":"))
      : tv.text("update_available", update.available);
    element("update").hidden = !update.available;
    element("update-line").textContent = line;
  }

  function fillState() {
    var screen = info.screen || tv.text("not_paired");
    var connection = '<span class="pill ' + (info.online ? "ok" : "bad") + '">' + tv.text(info.online ? "online" : "offline") + "</span> " +
      escape(tv.text("net_" + info.network)) + (info.ip ? " · " + escape(info.ip) : "");
    var rows = [
      ["row_screen", escape(screen)],
      ["row_connection", connection],
      ["row_shows", info.revision ? escape(tv.text("version_n", info.revision)) : "—"],
      ["row_kept", escape(tv.text("kept_value", info.images, info.videos, info.used, info.free))],
      ["row_device", '<span class="mono">' + escape([info.model, "Android " + info.android, info.size].join(" · ")) + "</span>"],
      ["row_versions", '<span class="mono">' + escape(tv.text("versions_value", info.app, info.player || "—")) + "</span>"],
    ];
    rows.push(["row_decoder", '<span class="mono">' + escape(info.decoder) + "</span>"]);
    if (info.lastError) rows.push(["row_last_error", escape(info.lastError)]);
    if (info.videoProblem) rows.push(["row_video_problem", '<span class="mono">' + escape(info.videoProblem) + "</span>"]);
    element("rows").innerHTML = rows.map(function (row) {
      return "<div><dt>" + escape(tv.text(row[0])) + "</dt><dd>" + row[1] + "</dd></div>";
    }).join("");
  }

  function escape(value) {
    return String(value).replace(/[&<>"']/g, function (c) { return "&#" + c.charCodeAt(0) + ";"; });
  }

  function select(panel) {
    var tabs = document.querySelectorAll(".tab");
    for (var i = 0; i < tabs.length; i++) tabs[i].classList.toggle("current", tabs[i].getAttribute("data-panel") === panel);
    var panels = document.querySelectorAll(".panel");
    for (var j = 0; j < panels.length; j++) panels[j].hidden = panels[j].id !== panel;
  }

  document.querySelectorAll(".tab").forEach(function (tab) {
    tab.addEventListener("focus", function () { select(tab.getAttribute("data-panel")); });
  });

  document.querySelectorAll("[data-act]").forEach(function (button) {
    button.addEventListener("click", function () { app.act(button.getAttribute("data-act")); });
  });

  element("disconnect").addEventListener("click", function () {
    element("action-list").hidden = true;
    element("confirm").hidden = false;
    element("cancel").focus();
  });
  element("cancel").addEventListener("click", function () {
    element("confirm").hidden = true;
    element("action-list").hidden = false;
    element("disconnect").focus();
  });

  // A touch screen has no Back key: the settings close with this button too (players.md, rule 26).
  element("close-settings").addEventListener("click", function () { app.act("close"); });

  element("server-save").addEventListener("click", function () {
    if (app.server(element("server-url").value) !== "ok") element("server-message").textContent = tv.text("server_invalid");
  });

  function pad() {
    var keys = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "erase", "0", "close"];
    element("pad").innerHTML = keys.map(function (key) {
      var word = key.length > 1;
      return '<button class="key' + (word ? " word" : "") + '" data-key="' + key + '">' + (word ? escape(tv.text(key)) : key) + "</button>";
    }).join("");
    element("pad").addEventListener("click", function (event) {
      var key = event.target.getAttribute("data-key");
      if (key === "close") app.act("close");
      else if (key === "erase") typed = typed.slice(0, -1);
      else if (key && typed.length < 4) typed += key;
      dots();
      if (typed.length === 4) check();
    });
    document.addEventListener("keydown", function (event) {
      if (!element("pin").hidden && /^[0-9]$/.test(event.key) && typed.length < 4) {
        typed += event.key;
        dots();
        if (typed.length === 4) check();
      }
    });
  }

  function dots() {
    var all = element("dots").children;
    for (var i = 0; i < all.length; i++) all[i].className = i < typed.length ? "on" : "";
  }

  function check() {
    var answer = app.code(typed).split(":");
    typed = "";
    dots();
    if (answer[0] === "ok") return showSettings();
    element("message").textContent = answer[0] === "locked" ? tv.text("code_locked", answer[1])
      : answer[1] === "1" ? tv.text("code_wrong_one") : tv.text("code_wrong", answer[1]);
  }

  if (info.needsCode) {
    element("pin").hidden = false;
    pad();
    document.querySelector('[data-key="5"]').focus();
  } else {
    showSettings();
  }
})();
