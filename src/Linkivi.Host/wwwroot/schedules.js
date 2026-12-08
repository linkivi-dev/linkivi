// « Programmer » (ecrans.md, rule 35 bis): day shortcuts, tags of the chosen zones or screens, « le lendemain » as one types,
// and the week of the screen chosen in the preview. Without script the form still posts what is ticked.
{
  const form = document.querySelector("[data-schedule-form]");
  if (form) {
    form.querySelectorAll("[data-days]").forEach((button) => {
      button.addEventListener("click", () => {
        const days = button.dataset.days;
        form.querySelectorAll('input[name="day"]').forEach((box) => { box.checked = days.includes(box.value); });
      });
    });

    form.querySelectorAll("[data-multi]").forEach((multi) => {
      const empty = multi.querySelector(".multi-empty");
      const refresh = () => {
        let any = false;
        multi.querySelectorAll(".multi-pop input").forEach((box) => {
          const tag = multi.querySelector(`[data-tag="${box.value}"]`);
          if (tag) tag.hidden = !box.checked;
          any ||= box.checked;
        });
        if (empty) empty.hidden = any;
      };
      multi.addEventListener("change", refresh);
      multi.querySelectorAll(".multi-tag").forEach((tag) => {
        tag.addEventListener("click", (event) => {
          event.preventDefault();
          const box = document.getElementById(tag.htmlFor);
          if (box) box.checked = false;
          refresh();
        });
      });
    });
    document.addEventListener("click", (event) => {
      form.querySelectorAll("[data-multi][open]").forEach((multi) => { if (!multi.contains(event.target)) multi.open = false; });
    });
    document.addEventListener("keydown", (event) => {
      if (event.key !== "Escape") return;
      form.querySelectorAll("[data-multi][open]").forEach((multi) => {
        multi.open = false;
        event.preventDefault();
        event.stopPropagation();
      });
    }, true);

    const start = form.querySelector('input[name="start"]');
    const end = form.querySelector('input[name="end"]');
    const nextDay = form.querySelector(".next-day");
    const minutes = (value) => /^\d\d:\d\d$/.test(value) ? Number(value.slice(0, 2)) * 60 + Number(value.slice(3)) : null;
    const showNextDay = () => {
      const a = minutes(start.value);
      const b = minutes(end.value);
      nextDay.hidden = a === null || b === null || b > a;
    };
    if (start && end && nextDay) {
      start.addEventListener("input", showNextDay);
      end.addEventListener("input", showNextDay);
    }

    const pick = form.querySelector("[data-week-pick]");
    pick?.addEventListener("change", () => {
      form.querySelectorAll("[data-week]").forEach((week) => { week.hidden = week.dataset.week !== pick.value; });
    });
  }
}
