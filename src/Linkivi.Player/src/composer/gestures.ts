// What the pointer does on the page (compositions.md, rules 15 and 16): choose, move with the guides, resize, turn, frame several,
// write a text in place, drop what the left rail drags, right click.
import { round, type Element } from "../composition/page.ts";
import { angle, bounds, resizeTurned, snap, within } from "./arrange.ts";
import type { Canvas } from "./canvas.ts";
import { h, icon } from "./dom.ts";
import type { Editor } from "./editor.ts";
import { placeAt } from "./factory.ts";
import { actions } from "./actions.ts";

type Corner = "nw" | "ne" | "sw" | "se";

export function wire(editor: Editor, canvas: Canvas): void {
  const store = editor.store;
  let menu: HTMLElement | null = null;
  const closeMenu = () => {
    menu?.remove();
    menu = null;
  };

  canvas.stage.addEventListener("pointerdown", (event) => {
    closeMenu();
    if (event.button !== 0 || editor.ui.editing !== null) return;
    const target = event.target as HTMLElement;
    if (target.closest(".ce-float")) return;
    const handle = target.closest<HTMLElement>("[data-handle]")?.dataset.handle;
    const chosen = store.chosen;
    if (handle && chosen.length === 1) {
      event.preventDefault();
      if (handle === "rot") rotate(event, chosen[0]!);
      else resize(event, chosen[0]!, handle as Corner);
      return;
    }
    const id = target.closest<HTMLElement>(".cx-el")?.dataset.id;
    if (!id) {
      marquee(event);
      return;
    }
    event.preventDefault();
    if (event.shiftKey) {
      store.select(store.selected.includes(id) ? store.selected.filter((s) => s !== id) : [...store.selected, id]);
      if (!store.selected.includes(id)) return;
    } else if (!store.selected.includes(id)) {
      store.select([id]);
    }
    move(event);
  });

  canvas.stage.addEventListener("dblclick", (event) => {
    const id = (event.target as HTMLElement).closest<HTMLElement>(".cx-el")?.dataset.id;
    const el = id ? store.find(id) : undefined;
    if (el?.type === "text") write(el);
  });

  canvas.stage.addEventListener("contextmenu", (event) => {
    const id = (event.target as HTMLElement).closest<HTMLElement>(".cx-el")?.dataset.id;
    if (!id) return;
    event.preventDefault();
    if (!store.selected.includes(id)) store.select([id]);
    closeMenu();
    menu = h("div", { class: "ce-menu", role: "menu", style: `left:${event.clientX}px;top:${event.clientY}px` },
      ...actions(editor).map((action) => action === null ? h("hr") :
        h("button", { type: "button", role: "menuitem", class: action.danger ? "danger" : "", onclick: () => { closeMenu(); action.run(); } }, icon(action.icon, true), action.label)));
    document.body.append(menu);
  });
  document.addEventListener("pointerdown", (event) => {
    if (menu && !menu.contains(event.target as Node)) closeMenu();
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") closeMenu();
  });

  canvas.stage.addEventListener("dragover", (event) => {
    if (!editor.dragging) return;
    event.preventDefault();
    if (event.dataTransfer) event.dataTransfer.dropEffect = "copy";
  });
  canvas.stage.addEventListener("drop", (event) => {
    if (!editor.dragging) return;
    event.preventDefault();
    const at = canvas.toPage(event.clientX, event.clientY);
    editor.add(placeAt(editor.dragging(), at.x, at.y, editor.page));
    editor.dragging = null;
  });

  /** Follows the pointer until it is let go; `end` gets whether it moved. */
  function follow(event: PointerEvent, step: (e: PointerEvent, dx: number, dy: number) => void, end: (moved: boolean) => void): void {
    const startX = event.clientX;
    const startY = event.clientY;
    let moved = false;
    const onMove = (e: PointerEvent) => {
      const dx = e.clientX - startX;
      const dy = e.clientY - startY;
      if (!moved && Math.abs(dx) + Math.abs(dy) < 3) return;
      moved = true;
      step(e, dx / editor.ui.scale, dy / editor.ui.scale);
    };
    const onUp = () => {
      window.removeEventListener("pointermove", onMove);
      window.removeEventListener("pointerup", onUp);
      window.removeEventListener("pointercancel", onUp);
      end(moved);
    };
    window.addEventListener("pointermove", onMove);
    window.addEventListener("pointerup", onUp);
    window.addEventListener("pointercancel", onUp);
  }

  function move(event: PointerEvent): void {
    const moving = store.chosen.filter((el) => !el.locked);
    if (moving.length === 0) return;
    const start = moving.map((el) => ({ el, x: el.x, y: el.y }));
    const box = bounds(moving);
    const others = editor.page.els.filter((el) => !el.hidden && !store.selected.includes(el.id));
    follow(event, (e, dx, dy) => {
      if (e.shiftKey) {
        if (Math.abs(dx) > Math.abs(dy)) dy = 0;
        else dx = 0;
      }
      let xs: number[] = [];
      let ys: number[] = [];
      if (editor.page.guides !== false) {
        const stuck = snap({ id: "", x: box.x + dx, y: box.y + dy, w: box.w, h: box.h }, others, editor.page.w, editor.page.h, 6 / editor.ui.scale);
        dx += stuck.dx;
        dy += stuck.dy;
        xs = stuck.xs;
        ys = stuck.ys;
      }
      start.forEach((s) => {
        s.el.x = round(s.x + dx);
        s.el.y = round(s.y + dy);
        canvas.redraw(s.el);
      });
      canvas.showGuides(xs, ys);
    }, (moved) => {
      canvas.showGuides([], []);
      if (moved) store.commit();
    });
  }

  function resize(event: PointerEvent, el: Element, corner: Corner): void {
    const start = { id: el.id, x: el.x, y: el.y, w: el.w, h: el.h };
    const ratio = el.type === "image" || el.type === "video" || el.type === "qr" || el.type === "icon";
    follow(event, (e, dx, dy) => {
      const next = resizeTurned(start, el.rot, corner, dx, dy, ratio || e.shiftKey);
      el.x = next.x;
      el.w = next.w;
      if (el.type !== "text") {
        el.y = next.y;
        el.h = next.h;
      }
      canvas.redraw(el);
    }, (moved) => {
      if (moved) store.commit();
    });
  }

  function rotate(event: PointerEvent, el: Element): void {
    follow(event, (e) => {
      const box = canvas.pageBox.getBoundingClientRect();
      const s = editor.ui.scale;
      el.rot = angle(box.left + (el.x + el.w / 2) * s, box.top + (el.y + el.h / 2) * s, e.clientX, e.clientY, e.shiftKey);
      canvas.redraw(el);
    }, (moved) => {
      if (moved) store.commit();
    });
  }

  /** A frame drawn from an empty place chooses what it touches; a simple click there chooses nothing. */
  function marquee(event: PointerEvent): void {
    const from = canvas.toPage(event.clientX, event.clientY);
    const kept = event.shiftKey ? [...store.selected] : [];
    follow(event, (e) => {
      const to = canvas.toPage(e.clientX, e.clientY);
      const frame = { x: Math.min(from.x, to.x), y: Math.min(from.y, to.y), w: Math.abs(to.x - from.x), h: Math.abs(to.y - from.y) };
      canvas.showFrame(frame);
      const touched = within(editor.page.els.filter((el) => !el.hidden), frame);
      store.select([...kept, ...touched.filter((id) => !kept.includes(id))]);
    }, (moved) => {
      canvas.showFrame(null);
      if (!moved && !event.shiftKey) store.select([]);
    });
  }

  /** Writes a text on the page (rule 9): Échap or a click elsewhere ends; an empty text goes. */
  function write(el: Element): void {
    const node = canvas.nodeOf(el.id)?.querySelector<HTMLElement>(".cx-words");
    if (!node || editor.ui.editing) return;
    editor.ui.editing = el.id;
    store.select([el.id]);
    node.contentEditable = "plaintext-only";
    if (node.contentEditable !== "plaintext-only") node.contentEditable = "true";
    node.spellcheck = false;
    node.focus();
    const range = document.createRange();
    range.selectNodeContents(node);
    window.getSelection()?.removeAllRanges();
    window.getSelection()?.addRange(range);
    const keys = (e: KeyboardEvent) => {
      e.stopPropagation();
      if (e.key === "Escape") node.blur();
    };
    const grow = () => canvas.decorate();
    node.addEventListener("keydown", keys);
    node.addEventListener("input", grow);
    node.addEventListener("blur", () => {
      node.removeEventListener("keydown", keys);
      node.removeEventListener("input", grow);
      node.contentEditable = "false";
      editor.ui.editing = null;
      const words = node.innerText.replace(/\n$/, "").slice(0, 2000);
      if (words.trim() === "") store.remove([el.id]);
      else store.update(el.id, { text: words });
    }, { once: true });
    canvas.decorate();
  }

  editor.write = (id: string) => {
    const el = store.find(id);
    if (el?.type === "text") write(el);
  };
}
