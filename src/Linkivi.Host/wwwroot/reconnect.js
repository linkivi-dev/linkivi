// Waiting screen when the server does not answer (interface.md, rules 1 to 5): a box over the page, the logo with its
// floating dots, a tiny try now and then (2 s, then up to 15 s, none while the tab is hidden), and the page back as soon as
// the server answers. On the /waiting page kept by the service worker, the box is already there and tries at once.
{
  const shortest = 2000;
  const longest = 15000;
  const onWaitingPage = document.body.classList.contains("waiting-page");
  let veil = onWaitingPage ? document.querySelector(".wait-veil") : null;
  let tries = 0;
  let timer = 0;
  let tick = 0;
  let probing = false;
  let edited = false;

  document.addEventListener("input", (event) => {
    if (event.target.closest?.("form") && !event.target.closest(".wait-veil")) edited = true;
  });

  const box = () => veil.querySelector(".wait-box");
  const say = (text) => {
    box().querySelector("#wait-text").textContent = text;
  };

  function schedule() {
    window.clearTimeout(timer);
    window.clearInterval(tick);
    if (!veil || document.hidden) return;
    const delay = Math.min(shortest + tries * 1000, longest);
    const due = Date.now() + delay;
    const bar = box().querySelector(".wait-bar i");
    const show = () => {
      const left = Math.max(0, due - Date.now());
      say(box().dataset.next.replace("{0}", String(Math.ceil(left / 1000))));
      bar.style.width = `${100 - (left / delay) * 100}%`;
    };
    show();
    tick = window.setInterval(show, 250);
    timer = window.setTimeout(probe, delay);
  }

  async function probe() {
    if (!veil || probing) return;
    probing = true;
    window.clearTimeout(timer);
    window.clearInterval(tick);
    say(box().dataset.trying);
    let up = false;
    try {
      const response = await fetch("/health", { cache: "no-store" });
      up = response.ok;
    } catch {
      up = false;
    }
    probing = false;
    if (up) back();
    else {
      tries += 1;
      schedule();
    }
  }

  function back() {
    const current = box();
    current.classList.add("is-back");
    current.querySelector("#wait-title").textContent = current.dataset.backTitle;
    say(current.dataset.backText);
    current.querySelector(".wait-note").textContent = current.dataset.backNote;
    window.setTimeout(() => {
      if (onWaitingPage || !edited) {
        window.location.replace(window.location.href);
        return;
      }
      hide();
    }, 1400);
  }

  function hide() {
    veil?.remove();
    veil = null;
    tries = 0;
    document.body.classList.remove("is-waiting");
    for (const child of document.body.children) child.inert = false;
  }

  function down() {
    if (veil) return;
    const template = document.getElementById("wait-template");
    if (!template) return;
    veil = document.createElement("div");
    veil.className = "wait-veil";
    veil.append(template.content.cloneNode(true));
    for (const child of document.body.children) child.inert = true;
    document.body.append(veil);
    document.body.classList.add("is-waiting");
    start();
  }

  function start() {
    veil.querySelector("[data-wait-retry]").addEventListener("click", () => {
      tries = 0;
      probe();
    });
    box().querySelector("[data-wait-retry]").focus();
    schedule();
  }

  document.addEventListener("visibilitychange", () => {
    if (!veil) return;
    if (document.hidden) {
      window.clearTimeout(timer);
      window.clearInterval(tick);
    } else probe();
  });
  window.addEventListener("online", () => veil && probe());
  window.addEventListener("offline", down);
  window.linkiviDown = down;

  if (onWaitingPage && veil) {
    start();
    probe();
  } else if ("serviceWorker" in navigator) {
    navigator.serviceWorker.register("/app-sw.js", { scope: "/" }).catch(() => {});
  }
}
