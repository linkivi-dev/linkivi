// What the page /player gives the player: delays, back-office address and texts in the browser's language.

export interface Texts {
  CodeInstruction: string;
  NoConnection: string;
  Offline: string;
  Loading: string;
  Downloading: string;
  LocalCopy: string;
  Starting: string;
}

export interface Config {
  address: string;
  pairingPollMs: number;
  heartbeatMs: number;
  sleepHeartbeatMs: number;
  statePollMs: number;
  offlineAfterMs: number;
  texts: Texts;
  type: string;
  version: string;
}

declare global {
  interface Window {
    LinkiviShell?: { type?: string; version?: string };
  }
}

export const playerVersion = "1.0";

export function readConfig(): Config {
  const data = document.body.dataset;
  const seconds = (value: string | undefined, fallback: number) => (Number(value) > 0 ? Number(value) : fallback) * 1000;
  const texts = JSON.parse(document.getElementById("player-texts")?.textContent ?? "{}") as Texts;
  const shell = window.LinkiviShell;
  return {
    address: data["address"] ?? location.host,
    pairingPollMs: seconds(data["pairingPoll"], 3),
    heartbeatMs: seconds(data["heartbeat"], 30),
    sleepHeartbeatMs: seconds(data["sleepHeartbeat"], 300),
    statePollMs: seconds(data["statePoll"], 60),
    offlineAfterMs: seconds(data["offlineAfter"], 60),
    texts,
    type: shell?.type ?? "web",
    version: shell?.version ?? playerVersion,
  };
}
