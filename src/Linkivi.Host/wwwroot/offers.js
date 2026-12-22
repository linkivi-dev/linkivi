"use strict";
// « Stockage » (facturation.md, rules 21 and 22): the total, the price and the button follow the number of GB chosen. The server decides.
{
  document.querySelectorAll("form[data-storage]").forEach((form) => {
    const input = form.querySelector("input[name='Input.Gigabytes']");
    const [total, amount, note, submit] = ["total", "amount", "note", "submit"].map((name) => form.querySelector(`[data-storage-${name}]`));
    const data = form.dataset;
    const [present, base, price, step, stepPrice, period, share] =
      [data.present, data.base, data.price, data.step, data.stepPrice, data.period, data.share].map(Number);
    const waiting = data.waiting ? Number(data.waiting) : null;
    const lang = document.documentElement.lang || "fr";
    const money = (value) => value.toLocaleString(lang, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const gb = (value) => data.gb.replace("{0}", value.toLocaleString(lang));
    const refresh = () => {
      const wanted = /^\d+$/.test(input.value.trim()) ? Number(input.value) : null;
      const same = wanted === null || wanted === (waiting ?? present);
      const chosen = wanted ?? waiting ?? present;
      const less = chosen < present;
      const change = less ? price - (price * chosen) / present : (stepPrice * (chosen - present)) / step;
      total.textContent = (less ? data.totalFrom : data.total).replace("{0}", gb(base + chosen));
      amount.textContent = chosen === present ? "" : `${less ? "−" : "+"} ${data.amount.replace("{0}", money(change * period))}`;
      note.textContent = less ? data.keepUntil : chosen > present ? data.today.replace("{0}", money(change * share)) : "";
      submit.disabled = same;
      submit.textContent = same ? data.same : less
        ? data.remove.replace("{0}", gb(present - chosen))
        : (chosen === present ? data.keep : data.add).replace("{0}", gb(chosen === present ? present : chosen - present));
    };
    input.addEventListener("input", refresh);
    refresh();
  });
}
