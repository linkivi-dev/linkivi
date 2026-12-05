// Navigation à la télécommande dans les pages de l'app : les flèches vont à l'élément le plus proche dans leur sens.
"use strict";
var LinkiviTv = (function () {
  var app = window.LinkiviApp;
  var texts = JSON.parse(app.texts());

  function text(key) {
    var value = texts[key] || key;
    for (var i = 1; i < arguments.length; i++) value = value.split("{" + (i - 1) + "}").join(String(arguments[i]));
    return value;
  }

  function translate(root) {
    var all = (root || document).querySelectorAll("[data-t]");
    for (var i = 0; i < all.length; i++) all[i].textContent = text(all[i].getAttribute("data-t"));
  }

  function focusables() {
    var all = document.querySelectorAll("button, input, [data-focus]");
    var shown = [];
    for (var i = 0; i < all.length; i++) {
      var rect = all[i].getBoundingClientRect();
      if (rect.width > 0 && rect.height > 0 && !all[i].disabled) shown.push(all[i]);
    }
    return shown;
  }

  var moves = { ArrowUp: [0, -1], ArrowDown: [0, 1], ArrowLeft: [-1, 0], ArrowRight: [1, 0] };

  function move(dx, dy) {
    var current = document.activeElement;
    var items = focusables();
    if (!current || items.indexOf(current) < 0) {
      if (items.length) items[0].focus();
      return;
    }
    var from = current.getBoundingClientRect();
    var fx = from.left + from.width / 2, fy = from.top + from.height / 2;
    var best = null, bestScore = Infinity;
    items.forEach(function (item) {
      if (item === current) return;
      var r = item.getBoundingClientRect();
      var x = r.left + r.width / 2 - fx, y = r.top + r.height / 2 - fy;
      var along = x * dx + y * dy;
      if (along <= 1) return;
      var across = Math.abs(x * dy) + Math.abs(y * dx);
      var score = along + across * 2;
      if (score < bestScore) { bestScore = score; best = item; }
    });
    if (best) best.focus();
  }

  document.addEventListener("keydown", function (event) {
    var step = moves[event.key];
    if (!step) return;
    if (event.target.tagName === "INPUT" && step[0] !== 0) return;
    event.preventDefault();
    move(step[0], step[1]);
  });

  return { app: app, text: text, translate: translate, focusFirst: function () { var items = focusables(); if (items.length) items[0].focus(); } };
})();
