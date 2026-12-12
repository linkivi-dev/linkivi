// What the page /player gives the player: delays, back-office address, texts in the browser's language and in every language (rule 13).
import type { FeedTexts } from "./feed/when.ts";

export interface Texts extends FeedTexts, Record<string, string> {
  CodeInstruction: string;
  ScanCode: string;
  NoConnection: string;
  Offline: string;
  Loading: string;
  Downloading: string;
  LocalCopy: string;
  Starting: string;
  Suspended: string;
  SuspendedHint: string;
}

export interface Config {
  address: string;
  pairingPollMs: number;
  heartbeatMs: number;
  sleepHeartbeatMs: number;
  statePollMs: number;
  offlineAfterMs: number;
  texts: Texts;
  /** The texts in every language of Linkivi, for a paired screen that follows its organization's (players.md, rule 13). */
  languages: Record<string, Texts>;
  /** The language of the page, the browser's. */
  browserLanguage: string;
  type: string;
  version: string;
  /** The build of this page's player, to compare with the one the server serves (players.md, rule 11 bis). */
  build: string;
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
  const shell = window.LinkiviShell ?? shellOfBridge() ?? shellOfAddress(location.search);
  return {
    address: data["address"] ?? location.host,
    pairingPollMs: seconds(data["pairingPoll"], 3),
    heartbeatMs: seconds(data["heartbeat"], 30),
    sleepHeartbeatMs: seconds(data["sleepHeartbeat"], 300),
    statePollMs: seconds(data["statePoll"], 60),
    offlineAfterMs: seconds(data["offlineAfter"], 60),
    texts,
    languages: JSON.parse(document.getElementById("player-languages")?.textContent ?? "{}") as Record<string, Texts>,
    browserLanguage: document.documentElement.lang,
    type: shell?.type ?? "web",
    version: shell?.version ?? playerVersion,
    build: data["build"] ?? "",
  };
}

/**
 * A shell that only opens a browser on the player gives its type and version in the address (Raspberry Pi, players.md, rule 31;
 * ADR 0028): « /player?shell=raspberry&version=1.0.12 ». Only short plain words are taken.
 */
export function shellOfAddress(search: string): { type: string; version?: string } | undefined {
  const query = new URLSearchParams(search);
  const type = query.get("shell");
  const version = query.get("version");
  if (!type || !/^[a-z]{1,20}$/.test(type)) {
    return undefined;
  }
  return version && /^[0-9][0-9.]{0,19}$/.test(version) ? { type, version } : { type };
}

/** A shell that cannot set window.LinkiviShell before the page (Android TV, ADR 0023) gives it through its bridge. */
function shellOfBridge(): { type?: string; version?: string } | undefined {
  try {
    const text = window.LinkiviNative?.shell();
    return text ? (JSON.parse(text) as { type?: string; version?: string }) : undefined;
  } catch {
    return undefined;
  }
}
