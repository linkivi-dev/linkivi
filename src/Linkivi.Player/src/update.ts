// A new web player reaches the screens by itself (players.md, rule 11 bis): when the server serves another build than the one running,
// the page reloads once; the screen shows what it kept meanwhile. Never twice for the same build, so a page the browser still serves
// from its cache cannot loop.

const key = "linkivi.reloadedFor";

/** Whether to reload: the server serves a build, this page knows its own, they differ, and no reload was tried for that build. */
export function shouldReload(served: string | null | undefined, running: string, tried: string | null): boolean {
  return !!served && running.length > 0 && served !== running && served !== tried;
}

/** Reloads the page for the build the server serves, when it is due. */
export function followBuild(served: string | null | undefined, running: string): boolean {
  let tried: string | null = null;
  try {
    tried = sessionStorage.getItem(key);
  } catch {
    // Without storage: one reload at most per page.
  }
  if (!shouldReload(served, running, tried)) return false;
  try {
    sessionStorage.setItem(key, served!);
  } catch {
    // Same.
  }
  location.reload();
  return true;
}
