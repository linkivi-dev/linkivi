// The code in colours (charte, « Code »), and what the browser says of an error in the words of the person. Pure logic, tested with node --test.

export type Part = "html" | "css" | "js";

type Say = (key: string, ...values: string[]) => string;

export function escape(text: string): string {
  return text.replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]!);
}

/** Each group of `pattern` in its class: `tk-c` comment, `tk-s` text, `tk-t` word of the language, `tk-n` number. */
function paint(source: string, pattern: RegExp, names: readonly string[]): string {
  let out = "";
  let at = 0;
  for (const match of source.matchAll(pattern)) {
    if (!match[0]) continue;
    out += escape(source.slice(at, match.index));
    out += `<span class="tk-${names[match.slice(1).findIndex((group) => group !== undefined)]}">${escape(match[0])}</span>`;
    at = match.index + match[0].length;
  }
  return out + escape(source.slice(at));
}

const css = /(\/\*[\s\S]*?(?:\*\/|$))|("[^"\n]*"?|'[^'\n]*'?)|((?:--)?[\w-]+(?=\s*:[^{}]*[;}])|@[\w-]+)|(#[\da-fA-F]{3,8}\b|-?\b\d*\.?\d+(?:[a-z]+|%)?)/g;
const js =
  /(\/\/[^\n]*|\/\*[\s\S]*?(?:\*\/|$))|("(?:\\.|[^"\\\n])*"?|'(?:\\.|[^'\\\n])*'?|`(?:\\.|[^`\\])*`?)|\b(const|let|var|function|return|if|else|for|of|in|while|do|switch|case|break|continue|new|this|class|extends|import|export|default|try|catch|finally|throw|typeof|true|false|null|undefined|async|await)\b|\b(\d+(?:\.\d+)?)\b/g;

/** Past this length the colours would slow down the typing. */
const longest = 60_000;

export function colored(source: string, part: Part): string {
  if (source.length > longest) return escape(source);
  if (part === "css") return paint(source, css, ["c", "s", "t", "n"]);
  if (part === "js") return paint(source, js, ["c", "s", "t", "n"]);
  let out = "";
  let at = 0;
  for (const match of source.matchAll(/<!--[\s\S]*?(?:-->|$)|<\/?[a-zA-Z][^>]*>?/g)) {
    out += escape(source.slice(at, match.index));
    out += match[0].startsWith("<!--") ? `<span class="tk-c">${escape(match[0])}</span>` : paint(match[0], /("[^"]*"?|'[^']*'?)|(^<\/?[\w-]+|\/?>$)/g, ["s", "t"]);
    at = match.index + match[0].length;
  }
  return out + escape(source.slice(at));
}

/** « Uncaught ReferenceError: x is not defined » → « « x » n'existe pas. » */
export function explain(message: string, t: Say): string {
  const text = message.replace(/^Uncaught (\(in promise\) )?/, "").replace(/^\w*Error: /, "");
  let found = /^(.+) is not defined/.exec(text) ?? /variable: (.+)/.exec(text);
  if (found) return t("JsNotDefined", found[1]);
  found = /^(.+) is not a function/.exec(text);
  if (found) return t("JsNotFunction", found[1]);
  if (/of null|null is not/.test(text)) return t("JsNotFound");
  found = /Identifier '(.+)' has already/.exec(text) ?? /redeclaration of \w+ (.+)/.exec(text);
  if (found) return t("JsTwice", found[1]);
  if (/end of input|missing \) |end of script|missing \}/.test(text)) return t("JsBrace");
  if (/Invalid or unexpected|unterminated|string literal/i.test(text)) return t("JsQuote");
  found = /Unexpected (?:token|identifier|number|string) ?'?([^']+)'?/.exec(text);
  if (found) return t("JsUnexpected", found[1]);
  return t("JsStops", text);
}
