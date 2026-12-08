// Fenêtre d'une scène (scenes.md, règle 8) : la liste choisie au milieu d'une partie y est montrée tout de suite, comme elle passerait
// si elle était publiée maintenant. Le serveur prépare l'aperçu de chaque liste dans un <template data-preview-of>.
{
  const form = document.querySelector("form[data-scene-form]");
  form?.addEventListener("change", (event) => {
    const select = event.target.closest("[data-part-select]");
    const part = select && form.querySelector(`.scene-part[data-part="${select.dataset.partSelect}"]`);
    if (!part) return;
    part.querySelector(".screen-slides")?.remove();
    const source = select.value && form.querySelector(`template[data-preview-of="${select.value}"]`);
    const slides = source?.content.querySelector(".screen-slides")?.cloneNode(true);
    if (!slides) return;
    part.prepend(slides);
    if (typeof turnSlides === "function") turnSlides(slides);
  });
}
