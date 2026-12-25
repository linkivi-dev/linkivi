// The animation in the middle of the screen (interface.md, rules 32 to 38; Linkivi.Ui/ActionShow.razor). A form sent by a button that acts
// shows a card until the answer. The answer is a new page: the card comes back there with its end, read from the message of that page.
(() => {
  const host = document.querySelector("[data-action-show]");
  const template = document.getElementById("action-show-template");
  if (!host || !template) return;

  const KEY = "linkivi-action";
  const LATE = 4000;
  const SHOWN = 1200;
  const FORGET = 120000;
  // What each kind draws, when it has no picture of its own.
  const PICTURES = { check: "test", add: "copy", install: "save", update: "save", send: "publish", work: "save" };
  const ITEMS = "main li[data-folder-item], main li[data-id], main li[data-screen], main li[data-schedule]";
  const idOf = (item) => item.dataset.folderItem || item.dataset.id || item.dataset.screen || item.dataset.schedule;
  const folder = () => new URLSearchParams(window.location.search).get("folder");
  let running = null;

  const draw = (kind, text) => {
    const show = template.content.firstElementChild.cloneNode(true);
    const picture = PICTURES[kind] ?? kind;
    show.dataset.kind = picture;
    show.querySelectorAll("[data-pic]").forEach((pic) => { if (pic.dataset.pic !== picture) pic.remove(); });
    show.querySelector("p").textContent = text;
    host.replaceChildren(show);
    return show;
  };

  const closeButton = (show) => {
    const close = document.createElement("button");
    close.type = "button";
    close.className = "btn btn-secondary";
    close.textContent = host.dataset.close;
    show.querySelector(".action-card").append(close);
    return close;
  };

  const stop = () => {
    if (!running) return;
    window.clearTimeout(running.late);
    running.show.remove();
    running = null;
    try { sessionStorage.removeItem(KEY); } catch {}
  };

  // What a button does: said by data-show, otherwise read from its look (charte « Boutons »). null: no animation.
  const kindOf = (button) => {
    if (!button || button.closest(".toasts, [data-copy-start], [data-copy-act]")) return null;
    if (button.dataset.show) return button.dataset.show === "none" ? null : button.dataset.show;
    const has = (icon) => Array.from(button.querySelectorAll("use")).some((use) => use.getAttribute("href")?.endsWith("#" + icon));
    const inMenu = button.closest(".menu") !== null;
    if (!inMenu && !button.classList.contains("btn")) return null;
    if (has("trash") || button.classList.contains("btn-danger")) return "remove";
    if (has("copy")) return "copy";
    if (button.classList.contains("btn-publish") && has("send")) return "publish";
    if (inMenu) return has("send") ? "publish" : null;
    if (button.value === "cancel") return null;
    if (button.value === "test") return "test";
    if (button.value === "check") return "check";
    if (button.value === "save") return "save";
    if (has("send")) return "send";
    return "work";
  };

  // One action at a time: a second press while the first one runs is not sent.
  window.addEventListener("submit", (event) => {
    if (!running) return;
    event.preventDefault();
    event.stopImmediatePropagation();
  }, true);

  // Last on the way up: a form another script sends itself (the import of files) keeps its own progress.
  window.addEventListener("submit", (event) => {
    if (event.defaultPrevented) return;
    const button = event.submitter;
    const form = event.target;
    if ((button?.getAttribute("formmethod") ?? form.getAttribute("method") ?? "get").toLowerCase() !== "post") return;
    const kind = kindOf(button);
    if (!kind) return;
    const show = draw(kind, host.dataset[kind] ?? host.dataset.work);
    // A phone has no Escape: the card can then be closed by hand, for a request that the browser stopped.
    const late = window.setTimeout(() => {
      show.querySelector("p").textContent = host.dataset.late;
      closeButton(show).addEventListener("click", stop);
    }, LATE);
    running = { show, late };
    const items = Array.from(document.querySelectorAll(ITEMS));
    const waiting = items.filter((item) => item.querySelector(".screen-pending")).map(idOf);
    const about = [window.location.pathname, window.location.search, form.getAttribute("id") ?? "", button.value].join(" ");
    try {
      sessionStorage.setItem(KEY, JSON.stringify({ kind, at: Date.now(), path: window.location.pathname, folder: folder(), about, known: items.map(idOf), waiting }));
    } catch {}
  });

  // The browser's own Escape stops the request: the card must not stay. Back brings a page kept in memory, with its card.
  window.addEventListener("keydown", (event) => { if (event.key === "Escape") stop(); });
  window.addEventListener("pageshow", (event) => { if (event.persisted) stop(); });

  const take = () => {
    try {
      const kept = JSON.parse(sessionStorage.getItem(KEY));
      sessionStorage.removeItem(KEY);
      return kept && Date.now() - kept.at < FORGET ? kept : null;
    } catch {
      return null;
    }
  };

  const wordsOf = (alert) => {
    const copy = alert.cloneNode(true);
    copy.querySelectorAll("a, button, form, .sr-only").forEach((part) => part.remove());
    return copy.textContent.replace(/\s+/g, " ").trim();
  };

  // The message in the open window first, since the form answered there; then a refusal in the page, then the one at the top.
  // A field refused under its label is said there: no card, and never the check of an older message still in the page.
  // A partial result (alert-warn) at the top ends without a card: its message alone says it.
  const endOf = () => {
    const seen = (alert) => alert.getClientRects().length > 0 && wordsOf(alert) !== "";
    const first = (selector) => Array.from(document.querySelectorAll(selector)).find(seen);
    const error = (place) => first(`${place} .alert-error[role=alert]:not([data-google-state]):not([data-canva-state]):not([data-email-failed])`);
    const success = (place) => first(`${place} .alert-success[role=status]`);
    const end = (alert) => alert && { good: alert.matches(".alert-success"), text: wordsOf(alert) };
    const top = first(".toasts .alert");
    if (top?.matches(".alert-warn") && !error(".overlay")) return null;
    const refusal = error(".overlay") ?? (success(".overlay") ? null : error(".toasts") ?? error("main"));
    if (!refusal && first("main form .error, .overlay .error")) return null;
    return end(refusal ?? success(".overlay") ?? top ?? success("main"));
  };

  const flash = (action) => {
    if (action.path !== window.location.pathname) return;
    document.querySelectorAll(ITEMS).forEach((item) => {
      const id = idOf(item);
      // Another folder, or the item that takes the place of a removed one, is not new.
      const fresh = action.kind !== "remove" && action.folder === folder() && !action.known.includes(id);
      const changed = action.kind !== "copy" && action.kind !== "add" && action.about.includes(id);
      const published = action.waiting.includes(id) && !item.querySelector(".screen-pending");
      if (!fresh && !changed && !published) return;
      item.classList.add("just-changed");
      item.addEventListener("animationend", (event) => { if (event.target === item) item.classList.remove("just-changed"); });
    });
  };

  const finish = (action) => {
    const end = endOf();
    if (!end) return;
    const show = draw(action.kind, end.text);
    show.classList.add(end.good ? "is-ok" : "is-bad");
    if (end.good) {
      // Drawn by the style sheet: the message at the top is the text of the page, said once to a screen reader.
      show.setAttribute("aria-hidden", "true");
      const words = show.querySelector("p");
      words.dataset.words = end.text;
      words.textContent = "";
      flash(action);
      window.setTimeout(() => {
        show.classList.add("leaving");
        window.setTimeout(() => show.remove(), 250);
      }, SHOWN);
      return;
    }
    const back = document.activeElement;
    const close = closeButton(show);
    const card = show.querySelector(".action-card");
    card.setAttribute("role", "alertdialog");
    card.setAttribute("aria-modal", "true");
    card.setAttribute("aria-labelledby", "action-show-text");
    const shut = () => {
      show.remove();
      document.removeEventListener("keydown", keys, true);
      if (back instanceof HTMLElement && back !== document.body) back.focus();
    };
    // « Fermer » is the only thing to reach: Tab stays on it, Escape closes the card and not the window under it.
    const keys = (event) => {
      if (event.key !== "Escape" && event.key !== "Tab") return;
      event.preventDefault();
      event.stopPropagation();
      if (event.key === "Escape") shut();
      else close.focus();
    };
    document.addEventListener("keydown", keys, true);
    close.addEventListener("click", shut);
    close.focus();
  };

  // A script that sends itself what a form would (the page editor): the same card, until the page it opens next or a refusal.
  window.linkiviAction = {
    begin(kind) {
      if (running) return false;
      const show = draw(kind, host.dataset[kind] ?? host.dataset.work);
      running = { show, late: 0 };
      return true;
    },
    leave(kind) {
      try {
        sessionStorage.setItem(KEY, JSON.stringify({ kind, at: Date.now(), path: "", folder: null, about: "", known: [], waiting: [] }));
      } catch {}
    },
    stop,
  };

  const last = take();
  if (last) finish(last);
})();
