import http from "node:http";
import fs from "node:fs";
import { execFileSync } from "node:child_process";
const dir = process.argv[2];
const types = { html: "text/html; charset=utf-8", js: "text/javascript", css: "text/css", mp4: "video/mp4" };
http.createServer((req, res) => {
  const [path, query] = req.url.split("?");
  if (path === "/log") {
    const text = decodeURIComponent(query);
    fs.appendFileSync(dir + "/log.txt", new Date().toISOString().slice(11, 23) + " " + text + "\n");
    res.end();
    if (text.startsWith("PHOTO ")) fs.writeFileSync(`${dir}/${text.slice(6)}.png`, execFileSync("adb", ["exec-out", "screencap", "-p"], { maxBuffer: 1e8 }));
    return;
  }
  const file = dir + (path === "/player" ? "/page.html" : path);
  if (!fs.existsSync(file)) return res.writeHead(404).end();
  res.writeHead(200, { "Content-Type": types[file.split(".").pop()], "Content-Length": fs.statSync(file).size });
  fs.createReadStream(file).pipe(res);
}).listen(8080);
