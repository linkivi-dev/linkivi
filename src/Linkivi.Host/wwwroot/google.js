// « Choisir dans Google… » (applications.md, rule 122; medias.md, rule 25; ADR 0043): opens Google's own window at the place chosen (GooglePlaces.razor),
// with the company's account; the ids of the files picked are posted back to the page, which reads them from Google.
{
  const form = document.querySelector("[data-google-picked]");
  const buttons = document.querySelectorAll("[data-google-pick]");
  if (form && buttons.length) {
    const box = document.querySelector("[data-google-error]");
    const fail = (message) => {
      box.textContent = message;
      box.hidden = false;
    };

    const load = (address) => new Promise((resolve, reject) => {
      if (window.gapi) {
        resolve();
        return;
      }
      const script = document.createElement("script");
      script.src = address;
      script.addEventListener("load", resolve);
      script.addEventListener("error", reject);
      document.head.append(script);
    });

    const library = () => new Promise((resolve, reject) => window.gapi.load("picker", { callback: resolve, onerror: reject }));

    // One place, one view: folders are asked for only where they are browsed, and « Mes dossiers » starts at the root; without a parent, Google
    // lists the folders of the whole Drive one after the other.
    const places = {
      recent: (view, { GRID }) => view.setMode(GRID),
      mine: (view, { LIST }) => view.setIncludeFolders(true).setParent("root").setMode(LIST),
      shared: (view, { GRID }) => view.setOwnedByMe(false).setMode(GRID),
      drives: (view, { LIST }) => view.setIncludeFolders(true).setEnableDrives(true).setMode(LIST),
    };

    const show = ({ token, project }, { googlePick, title }) => {
      const { picker } = window.google;
      const type = document.querySelector("[data-google-type][aria-pressed=true]");
      const view = new picker.DocsView(picker.ViewId.DOCS).setMimeTypes(type?.dataset.googleType ?? form.dataset.types);
      const builder = new picker.PickerBuilder();
      // Google's largest window; a small screen keeps the size Google picks.
      if (innerWidth >= 640 && innerHeight >= 400) builder.setSize(Math.min(1051, innerWidth - 32), Math.min(650, innerHeight - 32));
      builder
        .addView(places[googlePick](view, picker.DocsViewMode))
        .setTitle(type?.dataset.name ? `${title} · ${type.dataset.name}` : title)
        .enableFeature(picker.Feature.NAV_HIDDEN)
        .enableFeature(picker.Feature.MULTISELECT_ENABLED)
        .enableFeature(picker.Feature.SUPPORT_DRIVES)
        .setMaxItems(100)
        .setOAuthToken(token)
        .setAppId(project)
        .setLocale(document.documentElement.lang)
        .setCallback(({ action, docs }) => {
          if (action !== picker.Action.PICKED || !docs?.length) return;
          form.elements.FileIds.value = docs.map((file) => file.id).join(",");
          form.requestSubmit();
        })
        .build()
        .setVisible(true);
    };

    const types = document.querySelectorAll("[data-google-type]");
    types.forEach((type) => type.addEventListener("click", () => types.forEach((other) => other.setAttribute("aria-pressed", String(other === type)))));

    const busy = (on) => buttons.forEach((button) => { button.disabled = on; });
    buttons.forEach((button) => button.addEventListener("click", async () => {
      button.closest("details")?.removeAttribute("open");
      busy(true);
      box.hidden = true;
      try {
        const response = await fetch("/google/picker", { cache: "no-store" });
        if (!response.ok) {
          fail(form.dataset.failed);
          return;
        }
        const access = await response.json();
        await load(access.script);
        await library();
        show(access, button.dataset);
      } catch {
        fail(form.dataset.blocked);
      } finally {
        busy(false);
      }
    }));
  }

  // The foot repeats what the one file chosen becomes and, for another shape than the screens, the warning.
  const picker = document.querySelector("[data-google-picker]");
  if (picker) {
    const note = document.querySelector("[data-google-note]");
    const warn = document.querySelector("[data-google-warn]");
    const update = () => {
      const tile = picker.querySelector("input[type=radio][name=FileId]:checked")?.closest(".tile");
      if (!tile) return;
      note.textContent = tile.dataset.note;
      warn.textContent = tile.dataset.warn ?? "";
      warn.hidden = !tile.dataset.warn;
    };
    // Several files: a search keeps those already ticked.
    document.querySelector(".picker-bar form.search")?.addEventListener("submit", (event) => {
      const ticked = [...picker.querySelectorAll("input[data-order]")].map((box) => box.value);
      if (!ticked.length) return;
      const kept = document.createElement("input");
      kept.type = "hidden";
      kept.name = "file";
      kept.value = ticked.join(",");
      event.target.append(kept);
    });
    picker.querySelectorAll("input[name=FileId]").forEach((radio) => radio.addEventListener("change", update));
    update();
  }
}
