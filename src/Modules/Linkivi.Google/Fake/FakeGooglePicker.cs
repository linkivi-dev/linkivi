using System.Text.Json;
using Linkivi.Google.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Google;

/// <summary>
/// A window that stands for Google's in the tests and the demo: it answers the same calls as the script of Google (google.js uses no other)
/// and shows the files of <see cref="FakeGoogleFiles"/>.
/// </summary>
internal static class FakeGooglePicker
{
    public const string Path = "/google/fake/picker.js";

    public static string Script(IStringLocalizer<GoogleText> t)
    {
        var data = JsonSerializer.Serialize(new
        {
            title = t["PickTitle"].Value,
            select = t["PickSelect"].Value,
            cancel = t["PickCancel"].Value,
            files = FakeGoogleFiles.All.Select(f => new { id = f.Id, name = f.Name, view = f.Kind switch { GoogleFileKind.Sheets => "spreadsheets", GoogleFileKind.Docs => "documents", GoogleFileKind.Drive => "docs", _ => "presentations" }, type = TypeOf(f.Id, f.Kind) }),
        });
        return $"const fake = {data};\n" + Window;
    }

    private static string TypeOf(string id, GoogleFileKind kind) => kind != GoogleFileKind.Drive ? IGoogleFiles.TypesOf([kind])
        : FakeGoogleDrive.Find(id)?.Form switch { DriveForm.Video => "video/mp4", DriveForm.Pdf => "application/pdf", _ => "image/jpeg" };

    private const string Window = """
        window.gapi = { load: (_, { callback }) => callback() };
        class DocsView { constructor(view) { this.view = view; } setMimeTypes(types) { this.types = types.split(","); return this; } setIncludeFolders() { return this; } setEnableDrives() { return this; } setMode() { return this; } }
        class PickerBuilder {
          addView(shown) { this.view = shown.view; this.types = shown.types; return this; } enableFeature() { return this; } setMaxItems() { return this; } setOAuthToken() { return this; } setAppId() { return this; } setLocale() { return this; }
          setCallback(callback) { this.callback = callback; return this; }
          build() {
            return { setVisible: () => {
              const box = document.createElement("dialog");
              box.className = "picker-dialog";
              box.setAttribute("aria-label", fake.title);
              const heading = document.createElement("h2");
              heading.textContent = fake.title;
              const list = document.createElement("div");
              for (const file of fake.files.filter((f) => this.types ? this.types.includes(f.type) : f.view === this.view)) {
                const label = document.createElement("label");
                const tick = document.createElement("input");
                tick.type = "checkbox";
                tick.value = file.id;
                label.append(tick, " ", file.name);
                label.style.display = "block";
                list.append(label);
              }
              const button = (text, act) => {
                const made = document.createElement("button");
                made.type = "button";
                made.textContent = text;
                made.addEventListener("click", () => { box.remove(); act(); });
                return made;
              };
              const picked = () => [...list.querySelectorAll("input:checked")].map((tick) => ({ id: tick.value }));
              box.append(heading, list, button(fake.cancel, () => this.callback({ action: "cancel" })), " ",
                button(fake.select, () => this.callback({ action: "picked", docs: picked() })));
              document.body.append(box);
              box.showModal();
            } };
          }
        }
        window.google = { picker: { DocsView, PickerBuilder, ViewId: { PRESENTATIONS: "presentations", SPREADSHEETS: "spreadsheets", DOCUMENTS: "documents", DOCS: "docs" }, DocsViewMode: { LIST: "list", GRID: "grid" },
          Feature: { MULTISELECT_ENABLED: "multiselect", SUPPORT_DRIVES: "drives" }, Action: { PICKED: "picked", CANCEL: "cancel" } } };
        """;
}
