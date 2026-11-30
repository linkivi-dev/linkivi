// Character counters: an input with data-counter="id" updates the element with that id ("7 / 60").
document.addEventListener("input", (event) => {
  const input = event.target;
  const counter = input.dataset && input.dataset.counter && document.getElementById(input.dataset.counter);
  if (counter) {
    counter.textContent = `${input.value.length} / ${input.maxLength}`;
  }
});
