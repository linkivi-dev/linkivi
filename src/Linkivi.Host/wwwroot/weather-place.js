// The place of the weather (applications.md, rules 65 and 71), in the window of a screen and in the window of a Météo content: searched on
// « Rechercher » or Enter only, never while typing; the place chosen fills the hidden fields and, while it follows the place, the name.
{
  const lang = document.documentElement.lang || "fr";

  async function search(box) {
    const query = box.querySelector("[data-wx-query]");
    const status = box.querySelector("[data-wx-status]");
    const results = box.querySelector("[data-wx-results]");
    const text = query.value.trim();
    results.hidden = true;
    results.replaceChildren();
    if (!text) { status.textContent = box.dataset.invalid; return; }
    status.textContent = box.dataset.searching;
    let answer = null;
    try {
      const response = await fetch(`/weather/places?${new URLSearchParams({ q: text, lang })}`, { credentials: "same-origin" });
      answer = response.ok ? await response.json() : null;
    } catch { answer = null; }
    const places = answer?.places ?? [];
    if (places.length === 0) {
      status.textContent = answer?.status === "Unreachable" || answer?.status === 3 || answer === null ? box.dataset.down : box.dataset.none;
      return;
    }
    status.textContent = box.dataset.found;
    places.forEach((place) => {
      const item = document.createElement("li");
      const button = document.createElement("button");
      button.type = "button";
      button.dataset.wxPick = "";
      button.place = place;
      const name = document.createElement("b");
      name.textContent = place.name;
      const region = document.createElement("small");
      region.textContent = place.region;
      button.append(name, region);
      item.append(button);
      results.append(item);
    });
    results.hidden = false;
  }

  // The name follows the place while it is empty or still the one the place gave: « Lausanne », or « Météo · Lausanne » with a template.
  function follow(box, before, place) {
    const label = box.closest(".wg-inline, form")?.querySelector("[data-wx-label]");
    if (!label) return;
    const template = label.dataset.wxLabel || "{0}";
    const max = label.maxLength > 0 ? label.maxLength : 20;
    const named = (name) => template.replace("{0}", name).slice(0, max);
    const now = label.value.trim();
    if (now === "" || (before && now === named(before))) label.value = named(place.name);
    if (label.placeholder !== undefined && label.dataset.wxLabel) label.placeholder = named(place.name);
  }

  function choose(box, place) {
    const set = (name, text) => { box.querySelector(`[data-wx="${name}"]`).value = text; };
    const before = box.querySelector('[data-wx="name"]').value;
    set("name", place.name);
    set("region", place.region);
    set("lat", String(place.latitude));
    set("lon", String(place.longitude));
    box.querySelector('[data-wx-show="name"]').textContent = place.name;
    box.querySelector('[data-wx-show="region"]').textContent = place.region;
    box.querySelector("[data-wx-found]").hidden = false;
    box.querySelector("[data-wx-search-box]").hidden = true;
    box.classList.remove("invalid");
    box.querySelector(":scope > .error")?.remove();
    follow(box, before, place);
    box.querySelector('[data-wx="lat"]').dispatchEvent(new Event("input", { bubbles: true }));
  }

  document.addEventListener("click", (event) => {
    const box = event.target.closest?.("[data-wx-place]");
    if (!box) return;
    if (event.target.closest("[data-wx-search]")) void search(box);
    if (event.target.closest("[data-wx-change]")) {
      box.querySelector("[data-wx-found]").hidden = true;
      box.querySelector("[data-wx-search-box]").hidden = false;
      box.querySelector("[data-wx-query]").focus();
    }
    const picked = event.target.closest("[data-wx-pick]");
    if (picked?.place) choose(box, picked.place);
  });
  document.addEventListener("keydown", (event) => {
    if (event.key !== "Enter" || !event.target.matches?.("[data-wx-query]")) return;
    event.preventDefault();
    void search(event.target.closest("[data-wx-place]"));
  });
}
