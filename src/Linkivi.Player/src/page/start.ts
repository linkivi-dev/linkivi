// « Nouvelle page » (applications.md, rule 142): a file dropped or chosen is read by the server, then shown before it is kept.
import { h, icon, t } from "../composer/dom.ts";
import { token } from "../composer/upload.ts";
import type { PagePackage } from "./document.ts";
import { bytesOf, maxBytes, save, weight } from "./send.ts";

interface Read {
  name: string;
  size: number;
  package: PagePackage;
}

export function startWindow(root: HTMLElement): void {
  const find = <T extends HTMLElement>(selector: string) => root.querySelector<T>(selector)!;
  const input = find<HTMLInputElement>("[data-import-file]");
  const refused = find("[data-refused]");
  const choose = find("[data-choose] span");
  const label = choose.textContent;
  let read: Read | null = null;
  let reading = false;

  const refuse = (text: string) => {
    refused.textContent = text;
    refused.hidden = false;
    input.value = "";
  };

  const take = async (file: File | undefined) => {
    if (!file || reading) return;
    refused.hidden = true;
    if (file.size > maxBytes) {
      refuse(t("JsTooHeavy", weight(file.size)));
      return;
    }
    choose.textContent = t("JsLoading");
    reading = true;
    try {
      const body = new FormData();
      body.append("file", file);
      const answer = await fetch("/media/pages/import", { method: "POST", body, credentials: "same-origin", headers: { RequestVerificationToken: token() } });
      if (!answer.ok) {
        refuse(((await answer.json().catch(() => ({}))) as { text?: string }).text ?? t("JsNoNetwork"));
        return;
      }
      read = (await answer.json()) as Read;
      present(read);
    } catch {
      refuse(t("JsNoNetwork"));
    } finally {
      reading = false;
      choose.textContent = label;
    }
  };
  input.addEventListener("change", () => void take(input.files?.[0]));

  // Dropped anywhere in the window, until a file is there to look at.
  const dropped = (event: DragEvent) => {
    if (!event.dataTransfer?.types.includes("Files")) return;
    event.preventDefault();
    root.classList.toggle("is-over", event.type === "dragover" && !read);
    if (event.type === "drop" && !read) void take(event.dataTransfer.files[0]);
  };
  root.addEventListener("dragover", dropped);
  root.addEventListener("dragleave", dropped);
  root.addEventListener("drop", dropped);

  const present = (page: Read) => {
    const title = find("[data-title]");
    title.textContent = title.dataset.importTitle!;
    find("[data-choices]").hidden = true;
    find("[data-imported]").hidden = false;
    find("[data-import-foot]").hidden = false;
    find("[data-import-files]").replaceChildren(...rows(page));
    find("[data-weight]").textContent = t("JsWeight", weight(page.size), weight(maxBytes));
    find("[data-weight-bar]").style.width = `${Math.max(1, Math.min(100, (page.size / maxBytes) * 100))}%`;
    const name = find<HTMLInputElement>("[data-import-name]");
    name.value = page.name;
    name.focus();
  };

  // Chosen before this script was ready.
  void take(input.files?.[0]);

  find("[data-import]").addEventListener("click", async () => {
    if (!read) return;
    const name = find<HTMLInputElement>("[data-import-name]");
    const refusal = await save(root, "new", name.value, read.package);
    const line = find("[data-import-refused]");
    line.hidden = !refusal;
    line.textContent = refusal?.text ?? "";
    if (refusal?.reason === "name") name.focus();
  });
}

function rows({ package: page }: Read): HTMLElement[] {
  const files = Object.values(page.files);
  const images = files.filter((file) => file.type.startsWith("image/"));
  const others = files.filter((file) => !file.type.startsWith("image/"));
  const row = (picture: string, name: string, detail: string, tag?: string) =>
    h("li", { class: "file-row" }, h("span", { class: "ic" }, icon(picture)), h("span", {}, h("b", {}, name), h("small", {}, detail)), h("span", {}, tag ? h("span", { class: "tag tag-ok" }, tag) : null));
  const size = (some: typeof files) => weight(some.reduce((sum, file) => sum + bytesOf(file.data), 0));
  return [
    row("code", "index.html", t("JsFirst"), t("JsIndex")),
    ...(images.length > 0 ? [row("images", t("JsImages", images.length), size(images))] : []),
    ...(others.length > 0 ? [row("journal", t("JsOthers", others.length), size(others))] : []),
  ];
}
