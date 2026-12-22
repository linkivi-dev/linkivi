// The Store (applications.md, rule 18; StoreDialog.razor): the search looks among all the applications, whatever rubric or page is open, and
// « Installer » waits once pressed.
(() => {
  const plain = (text) => text.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();

  document.querySelectorAll("[data-store-search]").forEach((input) => {
    const store = input.closest(".store-modal");
    const view = store.querySelector("[data-store-view]");
    const results = store.querySelector("[data-store-results]");
    const grid = results.querySelector(".store-grid");
    const search = () => {
      const words = plain(input.value).split(/\s+/).filter(Boolean);
      const searching = words.length > 0;
      if (searching && grid.childElementCount === 0) {
        grid.append(results.querySelector("template").content.cloneNode(true));
      }
      let found = 0;
      Array.from(grid.children).forEach((card) => {
        const text = plain(card.dataset.search);
        card.hidden = !words.every((word) => text.includes(word));
        found += card.hidden ? 0 : 1;
      });
      view.hidden = searching;
      results.hidden = !searching;
      results.querySelector(".store-group").hidden = found === 0;
      results.querySelector("[data-store-empty]").hidden = found > 0;
      store.querySelector(".store-main").scrollTop = 0;
    };
    input.addEventListener("input", search);
    // Enter would press the first « Installer » of the window.
    input.addEventListener("keydown", (event) => { if (event.key === "Enter") event.preventDefault(); });
    // The browser puts the text back when coming back to the page.
    if (input.value) search();

    store.addEventListener("submit", (event) => {
      const button = event.submitter;
      if (!button?.dataset.busy) return;
      // After the form has been read: a disabled button is not sent.
      setTimeout(() => {
        store.querySelectorAll("[data-busy]").forEach((other) => { other.disabled = true; });
        button.textContent = button.dataset.busy;
      });
    });
  });

  // Coming back with the browser's Back: the page kept in memory still has its buttons waiting.
  window.addEventListener("pageshow", (event) => { if (event.persisted && document.querySelector(".store-modal")) location.reload(); });
})();
