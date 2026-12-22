// « Choisir dans Google Drive… » (applications.md, rules 122 and 128; ADR 0043): opens Google's own window with the company's account; the ids of the
// files picked are posted back to the page, which reads them from Google.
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

    const show = ({ token, project }) => {
      const { picker } = window.google;
      const view = (drives) => {
        const made = new picker.DocsView(picker.ViewId[form.dataset.view]).setIncludeFolders(true).setMode(picker.DocsViewMode.LIST);
        return drives ? made.setEnableDrives(true) : made;
      };
      new picker.PickerBuilder()
        .addView(view(false))
        .addView(view(true))
        .enableFeature(picker.Feature.MULTISELECT_ENABLED)
        .enableFeature(picker.Feature.SUPPORT_DRIVES)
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

    buttons.forEach((button) => button.addEventListener("click", async () => {
      button.disabled = true;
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
        show(access);
      } catch {
        fail(form.dataset.blocked);
      } finally {
        button.disabled = false;
      }
    }));
  }

  // The foot repeats what the file chosen becomes and, for another shape than the screens, the warning.
  const picker = document.querySelector("[data-google-picker]");
  if (picker) {
    const note = document.querySelector("[data-google-note]");
    const warn = document.querySelector("[data-google-warn]");
    const update = () => {
      const tile = picker.querySelector("input[name=FileId]:checked")?.closest(".tile");
      if (!tile) return;
      note.textContent = tile.dataset.note;
      warn.textContent = tile.dataset.warn ?? "";
      warn.hidden = !tile.dataset.warn;
    };
    picker.querySelectorAll("input[name=FileId]").forEach((radio) => radio.addEventListener("change", update));
    update();
  }
}
