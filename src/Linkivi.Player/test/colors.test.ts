import assert from "node:assert/strict";
import { test } from "node:test";
import { colored, explain } from "../src/page/colors.ts";

const plain = (html: string) => html.replace(/<[^>]+>/g, "").replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&quot;/g, '"').replace(/&amp;/g, "&");

test("the colours never change the code, whatever is written", () => {
  const codes = {
    html: `<!-- a --><section class="b">é & <b>c</b></section><img src='x' <`,
    css: `/* a */ body { --fond: #fff; content: "}"; margin: 0 -2px } @media (a`,
    js: "// a\nconst b = `c${d}` + 'e\\'f'; /* g",
  } as const;
  for (const part of ["html", "css", "js"] as const) assert.equal(plain(colored(codes[part], part)), codes[part]);
});

test("the code is shown, never run", () => {
  assert.ok(!colored("<script>alert(1)</script>", "html").includes("<script"));
  assert.ok(colored("const a = 1;", "js").startsWith('<span class="tk-t">const</span>'));
});

test("the errors of Chrome, Firefox and Safari are said in the words of the person", () => {
  const say = (message: string) => explain(message, (key, ...values) => [key, ...values].join(" "));
  assert.equal(say("Uncaught ReferenceError: heure is not defined"), "JsNotDefined heure");
  assert.equal(say("ReferenceError: Can't find variable: heure"), "JsNotDefined heure");
  assert.equal(say("Uncaught TypeError: Cannot set properties of null (setting 'x')"), "JsNotFound");
  assert.equal(say("Uncaught SyntaxError: Unexpected end of input"), "JsBrace");
  assert.equal(say("Uncaught SyntaxError: missing ) after argument list"), "JsBrace");
  assert.equal(say("Uncaught SyntaxError: Unexpected token '}'"), "JsUnexpected }");
  assert.equal(say("Uncaught Error: autre"), "JsStops autre");
});
