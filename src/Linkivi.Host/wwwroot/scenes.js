// Fenêtre d'une scène (scenes.md, règle 8) : le découpage et le format choisis renomment et redimensionnent les parties de la colonne,
// et la liste choisie au milieu d'une partie s'y affiche. L'aperçu suit par le CSS seul.
{
  const form = document.querySelector("form[data-scene-form]");
  const field = form?.querySelector("[data-part-names]");
  if (form && field) {
    const [whole, left, centre, right, top, middle, bottom] = field.dataset.partNames.split("|");
    const weights = { Full: [1], ThirdTwoThirds: [1, 2], Halves: [1, 1], TwoThirdsThird: [2, 1], Thirds: [1, 1, 1] };
    const checked = (name) => form.querySelector(`[name="${name}"]:checked`)?.value;
    const size = form.querySelector("[data-scene-size]");
    function update() {
      const portrait = checked("Input.Orientation") === "Portrait";
      const shares = weights[checked("Input.Layout")] ?? [1];
      const total = shares.reduce((a, b) => a + b, 0);
      const [width, height] = portrait ? [1080, 1920] : [1920, 1080];
      const names = shares.length === 1 ? [whole] : portrait ? [top, middle, bottom] : [left, centre, right];
      if (shares.length === 2) names.splice(1, 1);
      shares.forEach((share, index) => {
        const row = field.querySelector(`[data-part="${index + 1}"]`);
        if (!row) return;
        row.querySelector("[data-part-name]").textContent = names[index];
        const along = Math.round(((portrait ? height : width) * share) / total);
        row.querySelector("[data-part-size]").textContent = portrait ? `${width} × ${along}` : `${along} × ${height}`;
      });
      if (size) size.textContent = `${width} × ${height}`;
    }
    form.addEventListener("change", (event) => {
      const select = event.target.closest("[data-part-select]");
      if (select) {
        const shown = field.querySelector(`[data-part-list="${select.dataset.partSelect}"]`);
        if (shown) shown.textContent = select.value ? select.options[select.selectedIndex].textContent : shown.dataset.none ?? "";
      }
      if (event.target.name === "Input.Layout" || event.target.name === "Input.Orientation") update();
    });
  }
}
