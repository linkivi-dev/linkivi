// The calls of contract v1 (contracts/player-v1.json, ADR 0010), typed from the contract.
import type { components } from "./contract.ts";

export type PairingCode = components["schemas"]["PairingCode"];
export type PlayerState = components["schemas"]["PlayerState"];
export type PlayerImage = components["schemas"]["PlayerImage"];
export type PlayerHeartbeat = components["schemas"]["PlayerHeartbeat"];
export type PairingDevice = components["schemas"]["PairingDevice"];
export type PlayerFeed = components["schemas"]["PlayerFeed"];

const prefix = "/api/player/v1";

/** The server refused the token: the screen was deleted. */
export class Unauthorized extends Error {}

function bearer(token: string): Record<string, string> {
  return { Authorization: `Bearer ${token}` };
}

async function checked(response: Response): Promise<Response> {
  if (response.status === 401) {
    throw new Unauthorized();
  }
  if (!response.ok) {
    throw new Error(`HTTP ${response.status}`);
  }
  return response;
}

/** A new code; the player says what it is and the size of its picture, so the back-office can show it (ecrans.md, rule 3 bis). */
export async function requestCode(device: PairingDevice): Promise<PairingCode> {
  const response = await fetch(`${prefix}/pairing`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(device) });
  return (await (await checked(response)).json()) as PairingCode;
}

/** True once the code is typed, false while waiting, null when the code expired. */
export async function pairingStatus(secret: string): Promise<boolean | null> {
  const response = await fetch(`${prefix}/pairing`, { headers: bearer(secret), cache: "no-store" });
  if (response.status === 404) {
    return null;
  }
  return ((await (await checked(response)).json()) as { paired: boolean }).paired;
}

export async function state(token: string): Promise<PlayerState> {
  return (await (await checked(await fetch(`${prefix}/state`, { headers: bearer(token), cache: "no-store" }))).json()) as PlayerState;
}

export async function heartbeat(token: string, body: PlayerHeartbeat): Promise<void> {
  await checked(await fetch(`${prefix}/heartbeat`, {
    method: "POST",
    headers: { ...bearer(token), "Content-Type": "application/json" },
    body: JSON.stringify(body),
  }));
}

/**
 * Downloads an image or a video, telling the share received so far when the server gives the size; the body is handed on as it arrives,
 * so that a big video is written to the device without ever being whole in memory.
 */
export async function download(token: string, url: string, onShare: (share: number) => void): Promise<Response> {
  const response = await checked(await fromStoreOrServer(token, url));
  const size = Number(response.headers.get("Content-Length"));
  if (!response.body || !(size > 0)) {
    return response;
  }
  let received = 0;
  const counted = response.body.pipeThrough(
    new TransformStream<Uint8Array, Uint8Array>({
      transform(chunk, out) {
        received += chunk.length;
        onShare(Math.min(1, received / size));
        out.enqueue(chunk);
      },
    }),
  );
  return new Response(counted, { headers: { "Content-Type": response.headers.get("Content-Type") ?? "", "Content-Length": String(size) } });
}

const mediaAddress = /\/media\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** The address of a media's file (« /media/{id} »), as opposed to a feed's image. */
export function isMediaAddress(url: string): boolean {
  return mediaAddress.test(new URL(url, "http://player").pathname);
}

/**
 * A media in the object store is downloaded there, through the signed address the server gives (ADR 0041), without the token; any
 * failure there (address out of date, store refusing the browser) downloads it from the server as before.
 */
export async function fromStoreOrServer(token: string, url: string, get: typeof fetch = fetch): Promise<Response> {
  const fromServer = () => get(url, { headers: bearer(token) });
  if (!isMediaAddress(url)) {
    return fromServer();
  }
  let link: string | null = null;
  try {
    const answer = await get(`${url}/link`, { headers: bearer(token), cache: "no-store" });
    if (answer.status === 401) {
      return answer;
    }
    link = answer.ok ? ((await answer.json()) as { url?: string | null }).url ?? null : null;
  } catch {
    link = null;
  }
  if (!link) {
    return fromServer();
  }
  try {
    const stored = await get(link);
    return stored.ok ? stored : fromServer();
  } catch {
    return fromServer();
  }
}

/** Opens the event stream; resolves when it ends. */
export async function events(token: string, signal: AbortSignal, onChunk: (text: string) => void): Promise<void> {
  const response = await checked(await fetch(`${prefix}/events`, { headers: bearer(token), signal, cache: "no-store" }));
  const reader = response.body?.getReader();
  if (!reader) {
    return;
  }
  const decoder = new TextDecoder();
  for (;;) {
    const { done, value } = await reader.read();
    if (done) {
      return;
    }
    onChunk(decoder.decode(value, { stream: true }));
  }
}
