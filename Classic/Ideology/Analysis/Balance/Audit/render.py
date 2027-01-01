"""Create an offline, self-contained workshop catalogue from the HSK audit CSV."""
import argparse
import csv
import json
from pathlib import Path


FIELDS = (
    "id station stationName group role recipe recipeName product research "
    "inputs decision comment oldUser newUser"
).split()


def read_rows(stream):
    table = csv.DictReader(stream, delimiter=";")
    missing = set(FIELDS).difference(table.fieldnames or [])
    if missing:
        raise ValueError("Отсутствуют колонки " + ", ".join(sorted(missing)))
    rows = []
    ids = set()
    for source in table:
        if None in source:
            raise ValueError(f"Лишние поля в строке {table.line_num}")
        item = {key: (source[key] or "").strip() for key in FIELDS}
        if not all(item[key] for key in ("id", "recipe", "station")) or item["id"] in ids:
            raise ValueError(f"Пустой или повторный идентификатор в строке {table.line_num}")
        ids.add(item["id"])
        for key in ("oldUser", "newUser"):
            if item[key] not in ("0", "1"):
                raise ValueError(f"Ожидалось 0 или 1 в поле {key}, строка {table.line_num}")
            item[key] = int(item[key])
        rows.append(item)
    return rows


def render(stream):
    # Keep CSV text inert even if an ingredient or comment contains a closing script tag.
    data = json.dumps(read_rows(stream), ensure_ascii=False, separators=(",", ":"))
    return TEMPLATE.replace("@@DATA@@", data.replace("<", r"\u003c"))


TEMPLATE = r"""<!doctype html>
<html lang="ru">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="dark">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>Станки и рецепты · Hardcore SK</title>
<style>
:root{
  --bg:#10161d;--surface:#18212b;--panel:#1d2935;--line:#364858;--muted:#aabed0;
  --text:#edf3f7;--gold:#ffca76;--ok:#87ddbc;--danger:#ffac98;--info:#9fcbff;
  --sans:"Segoe UI",system-ui,sans-serif;
}
*{box-sizing:border-box}
body{margin:0;color:var(--text);background:var(--bg);font:15px/1.44 var(--sans);font-variant-numeric:tabular-nums}
button,input,select{font:inherit;color:inherit;background:#101923;border:1px solid var(--line);border-radius:5px;min-height:40px;padding:8px 11px;max-width:100%}
button,select,summary{cursor:pointer}
button:hover:not(:disabled),select:hover{border-color:var(--gold);background-color:#2b3843}
button:disabled{opacity:.42;cursor:default}
:focus-visible{outline:2px solid var(--gold);outline-offset:3px}
input::placeholder{color:#92a9ba}
button,code,article,.desc,h2,h3{overflow-wrap:anywhere}
code{font:12px/1.55 Consolas,monospace;color:#9eb8ce}
h1,h2,h3,p{margin:0}
small,.muted,.desc{color:var(--muted)}
small{font-size:13px}
h1{font-size:clamp(23px,3vw,34px);line-height:1.15;font-weight:650;letter-spacing:-.7px}
h2{font-size:22px;line-height:1.25}
h3{font-size:17px;font-weight:650;line-height:1.3}
.wrap{width:min(1580px,96%);margin:auto}
header{background:linear-gradient(112deg,#253441,#15202a 70%);border-top:3px solid var(--gold);border-bottom:1px solid var(--line)}
.head,.brand,.nav,.between,.nums,.line,.chips{display:flex;align-items:center;gap:12px}
.head,.between{justify-content:space-between}
.head{padding:21px 0;flex-wrap:wrap}
.brand svg{height:61px;width:55px;flex-shrink:0}
.kicker{font-size:11px;letter-spacing:1.7px;text-transform:uppercase;color:var(--gold);font-weight:700;margin-bottom:5px}
.nums{display:grid;grid-template-columns:repeat(4,1fr);gap:18px}
.nums>div{border-left:1px solid #405263;padding-left:17px;display:grid;gap:3px}
.nums strong{font-size:23px;font-weight:600;line-height:1.2}
.nums small{font-size:12px}
.gold{color:var(--gold)}
.green{color:var(--ok)}
.filters{display:grid;grid-template-columns:minmax(230px,2fr) minmax(125px,.85fr) minmax(150px,1fr) minmax(140px,.92fr) minmax(145px,.94fr) auto;gap:11px;align-items:end;margin:18px auto 10px}
.filters label{min-width:0;display:grid;gap:5px;font-size:12px;color:var(--muted)}
.filters select,.filters input{width:100%;font-size:14px;color:var(--text);height:42px}
.filters button{height:42px;font-size:14px}
.legend{font-size:13px;color:var(--muted);gap:10px;display:flex;justify-content:space-between;flex-wrap:wrap;margin:11px 0 16px}
#counts{color:var(--text)}
.grid{display:grid;grid-template-columns:minmax(260px,22%) minmax(0,1fr);gap:18px;align-items:start}
aside,article,.panel,.empty{background:var(--surface);border:1px solid var(--line);border-radius:7px}
aside{position:sticky;top:10px;overflow:hidden}
aside summary{padding:13px;font-size:13px;font-weight:600;letter-spacing:.2px;background:var(--panel)}
#roster{max-height:calc(100vh - 135px);overflow-y:auto;scrollbar-color:#50687c #151e26;scrollbar-width:thin}
.station{display:flex;align-items:center;justify-content:space-between;text-align:left;gap:8px;width:100%;border:0;border-bottom:1px solid #2b3a47;border-left:3px solid transparent;border-radius:0;background:transparent;padding:10px 12px;font-size:14px}
.station:focus-visible{outline-offset:-3px}
.station[aria-pressed=true]{background:#343435;color:var(--gold);border-left-color:var(--gold)}
.station small{color:var(--muted);white-space:nowrap}
#all{font-weight:600;border-top:1px solid var(--line)}
.panel{padding:17px 19px;background:var(--panel);margin-bottom:13px}
.panel .desc{font-size:14px;margin-top:8px}
.nav{flex-shrink:0;gap:7px}
.nav button{font-size:19px;width:41px;padding:4px}
.nav small{min-width:57px;text-align:center}
.line,.chips{flex-wrap:wrap;gap:7px}
.chips{margin-top:12px;font-size:13px}
.chips>span{padding:4px 9px;border-radius:4px;background:#131d27}
#cards{display:grid;gap:11px;grid-template-columns:repeat(auto-fit,minmax(min(465px,100%),1fr))}
article{padding:16px 17px;min-width:0}
article .between{align-items:flex-start}
article .between>div:first-child{min-width:0}
.badge{flex-shrink:0;font-size:12px;font-weight:600;padding:4px 8px;border-radius:4px;background:#2c3a47;color:#d4dfeb}
.ask{background:#473b27;color:var(--gold)}
.done{background:#193f38;color:var(--ok)}
.move{background:#213b58;color:var(--info)}
.out{background:#482f2d;color:var(--danger)}
.where{padding:0;min-height:0;border:0;text-align:left;background:none;color:var(--info);font-size:13px;margin:0 0 6px}
.where:hover{text-decoration:underline}
.state{display:flex;gap:8px;align-items:center;color:var(--muted);font-size:13px;margin:10px 0;flex-wrap:wrap}
.state strong{font-weight:600}
.was{color:var(--danger)}
.now{color:var(--ok)}
dl{margin:12px 0 0;border-top:1px solid var(--line);padding-top:10px;display:grid;grid-template-columns:99px minmax(0,1fr);gap:5px;font-size:14px}
dd{margin:0;white-space:pre-wrap}
dt{color:var(--muted)}
.note{margin-top:13px;padding:9px 11px;border-left:2px solid #58758d;background:#131d26;font-size:14px;white-space:pre-wrap}
.note.asking{border-color:var(--gold)}
details.links{font-size:13px;color:var(--muted);margin-top:11px}
details.links[open] summary{margin-bottom:6px}
details.links button{display:block;text-align:left;width:100%;min-height:32px;margin-top:4px;font-size:13px}
.route{font-size:13px;color:var(--info);margin-top:6px}
.empty{text-align:center;padding:35px 20px}
.empty p{margin:9px 0 17px}
#more{margin-top:13px;width:100%;background:#213343}
#more[hidden]{display:none}
footer{padding:20px 0 28px;color:var(--muted);font-size:13px}
@media(min-width:1450px){#cards{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:1110px){
  .filters{grid-template-columns:2fr 1.2fr 1.2fr}
  .grid{grid-template-columns:245px minmax(0,1fr);gap:12px}
  .nums{gap:10px}
  .nums>div{padding-left:12px}
}
@media(max-width:820px){
  .wrap{width:94%}
  .grid{grid-template-columns:minmax(0,1fr)}
  aside{position:static}
  #roster{max-height:255px}
  .filters{grid-template-columns:repeat(2,minmax(0,1fr))}
  .filters label:first-child{grid-column:span 2}
  .filters button{grid-column:span 2}
  .nums{width:100%;margin-top:6px;gap:4px}
  .nums small{font-size:11px}
  .nums>div{padding-left:8px}
  .nums strong{font-size:20px}
  .panel,.head,article{padding-top:13px;padding-bottom:13px}
  .panel .between{flex-wrap:wrap}
}
@media(max-width:520px){
  .panel,article{padding:13px}
  dl{grid-template-columns:minmax(0,1fr);gap:2px}
  dt{font-size:12px;margin-top:4px}
  article .between{flex-wrap:wrap;gap:6px}
  .nums{grid-template-columns:repeat(2,1fr);gap:10px}
  .brand svg{height:52px;width:46px}
  .kicker{font-size:10px}
  .legend{font-size:12px}
}
</style>
</head>
<body>
<header>
  <div class="wrap head">
    <div class="brand">
      <svg viewBox="0 0 60 66" aria-hidden="true">
        <path d="M30 2 57 17v32L30 64 3 49V17Z" fill="#141e26" stroke="#ffca76" stroke-width="2"/>
        <path d="M9 23h17v-4h23v10h-6q-8 9 2 14h2v5H20v-5q10-2 5-11Q13 30 9 23Z" fill="#ffca76"/>
        <path d="M27 27h22" stroke="#141e26" stroke-width="2"/>
      </svg>
      <div><p class="kicker">Hardcore SK &nbsp;/&nbsp; RimWorld 1.7</p><h1>Станки и рецепты</h1></div>
    </div>
    <div class="nums">
      <div><strong id="benchCount"></strong><small>Станков в обзоре</small></div>
      <div><strong id="recipeCount"></strong><small>Рецептов после правок</small></div>
      <div><strong class="green" id="changes"></strong><small>Сменили станки</small></div>
      <div><strong class="gold" id="review"></strong><small>К обсуждению</small></div>
    </div>
  </div>
</header>
<main class="wrap">
  <noscript>Для поиска и просмотра справочника включите JavaScript в браузере.</noscript>
  <div class="filters" id="filters" role="search" aria-label="Поиск по справочнику">
    <label>Поиск по всем станкам<input id="query" type="search" placeholder="Например, лук или кожа" autocomplete="off"></label>
    <label>Где искать<select id="field">
      <option value="any">Во всех полях</option><option value="name">В рецептах</option>
      <option value="bench">В станках</option><option value="inputs">В ингредиентах</option>
      <option value="product">В продукции</option><option value="research">В исследованиях</option>
    </select></label>
    <label>Группа<select id="group"><option value="">Все группы</option></select></label>
    <label>Решение<select id="decision"><option value="">Все решения</option></select></label>
    <label>Назначение<select id="status">
      <option value="">До и после</option><option value="after">После правок</option>
      <option value="before">До правок</option><option value="changed">Изменилось</option>
      <option value="added">Добавлено сюда</option><option value="removed">Убрано отсюда</option>
    </select></label>
    <button id="reset">Сбросить</button>
  </div>
  <div class="legend">
    <span id="counts" aria-live="polite"></span>
    <span>«До» и «После» относятся к станку. Материалы указаны после правок. Для еды количество может означать питательность.</span>
  </div>
  <div class="grid">
    <aside>
      <details id="menu" open>
        <summary id="menuTitle">Выбрать станок</summary>
        <button id="all" class="station">Все результаты</button>
        <div id="roster"></div>
      </details>
    </aside>
    <section aria-label="Рецепты">
      <div class="panel" id="panel">
        <div class="between">
          <div><div class="kicker" id="kind"></div><h2 id="title"></h2></div>
          <div class="nav" aria-label="Листание станков">
            <button type="button" id="prev" aria-label="Предыдущий станок" title="Предыдущий станок">←</button>
            <small id="position"></small>
            <button type="button" id="next" aria-label="Следующий станок" title="Следующий станок">→</button>
          </div>
        </div>
        <p class="desc" id="role"></p>
        <div class="chips" id="chips"></div>
      </div>
      <div id="cards"></div>
      <button id="more" hidden>Показать ещё</button>
    </section>
  </div>
</main>
<footer class="wrap">Поиск учитывает все введённые слова и не различает «е» и «ё». Нажмите / для поиска, Esc для очистки. У каждого станка показано число подходящих назначений.</footer>
<script type="application/json" id="source">@@DATA@@</script>
<script>
"use strict";
const $ = id => document.getElementById(id);
const rows = JSON.parse($("source").textContent);
const ru = new Intl.Collator("ru", {numeric:true, sensitivity:"base"});
const number = new Intl.NumberFormat("ru");
const fmt = n => number.format(n);
const normalize = s => s.toLocaleLowerCase("ru").replace(/ё/g,"е");
const symbols = {"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"};
const html = s => String(s).replace(/[&<>"']/g, c => symbols[c]);
const print = (id, value) => { $(id).textContent = value; };
const narrow = matchMedia("(max-width:820px)");
const byRecipe = new Map(), byStation = new Map();
const contains = r => r.newUser === 1;
const changed = r => r.newUser !== r.oldUser;
const discussed = r => r.decision === "Обсудить";
const unique = list => new Set(list.map(r=>r.recipe)).size;
const sizeIf = (list,predicate) => list.reduce((n,r) => n + Number(predicate(r)), 0);
const decisionColors = new Map([
  ["Оставить",""], ["Обсудить","ask"], ["Перенесено","move"],
  ["Добавлено","done"], ["Исправлено","done"], ["Удалено","out"]
]);
const statuses = new Map([
  ["", () => true], ["after",contains], ["before",r => r.oldUser === 1],
  ["changed",changed], ["added",r => changed(r) && contains(r)],
  ["removed",r => changed(r) && !contains(r)]
]);

// Index all fields once. Always keep complete cross-station links even after filtering.
for (const r of rows) {
  r.stationName ||= r.station;
  r.recipeName ||= r.recipe;
  r.group ||= "Без группы";
  if (!byRecipe.has(r.recipe)) byRecipe.set(r.recipe, []);
  byRecipe.get(r.recipe).push(r);
  if (!byStation.has(r.station)) {
    byStation.set(r.station, {key:r.station,name:r.stationName,group:r.group,role:r.role,rows:[]});
  }
  byStation.get(r.station).rows.push(r);
  const fields = {
    name: normalize(r.recipeName+" "+r.recipe),
    bench: normalize([r.stationName,r.station,r.group,r.role].join(" ")),
    product: normalize(r.product), inputs: normalize(r.inputs), research: normalize(r.research)
  };
  fields.any = Object.values(fields).join(" ")+" "+normalize(r.comment+" "+r.decision+" "+r.id);
  r.search = fields;
}
const stations = [...byStation.values()].sort((a,b) => ru.compare(a.name,b.name) || ru.compare(a.key,b.key));
const nameCount = new Map();
for (const b of stations) {
  nameCount.set(b.name,(nameCount.get(b.name)||0)+1);
  b.before = sizeIf(b.rows, r => r.oldUser === 1);
  b.after = sizeIf(b.rows, contains);
  b.added = sizeIf(b.rows, statuses.get("added"));
  b.removed = sizeIf(b.rows, statuses.get("removed"));
}
function benchLabel(key) {
  const b = byStation.get(key);
  return nameCount.get(b.name)>1 ? b.name+" · "+b.key : b.name;
}
rows.sort((a,b) => ru.compare(a.recipeName,b.recipeName) || ru.compare(a.stationName,b.stationName)
  || ru.compare(a.id,b.id));
print("benchCount",fmt(stations.length));
print("recipeCount",fmt(unique(rows.filter(contains))));
print("changes",fmt(unique(rows.filter(r => changed(r) && r.decision !== "Удалено"))));
print("review",fmt(unique(rows.filter(discussed))));
for (const name of [...new Set(rows.map(r => r.group))].sort(ru.compare)) {
  $("group").add(new Option(name,name));
}
const decisions = new Set(rows.map(r => r.decision).filter(Boolean));
for (const d of new Set([...decisionColors.keys(), ...decisions])) {
  if (decisions.has(d)) $("decision").add(new Option(d,d));
}

const pageSize = 40;
let selected = "", matching = [], filtered = [], visible = [], shown = 0;
function route(r) {
  if (!changed(r)) return "";
  const related = byRecipe.get(r.recipe).filter(x=>x.station!==r.station);
  const added = related.filter(statuses.get("added"));
  const removed = related.filter(statuses.get("removed"));
  const other = contains(r) ? removed : added;
  if (other.length) {
    return '<p class="route">'+ (contains(r) ? "Перенос со станка · " : "Перенос на станок · ")
      +other.map(x=>html(benchLabel(x.station))).join(", ")+"</p>";
  }
  if (!contains(r)) {
    const rest = related.filter(contains);
    if (rest.length) return '<p class="route">Остаётся на станках · '
      +rest.map(x=>html(benchLabel(x.station))).join(", ")+"</p>";
    return '<p class="route">После правок в таблице нет других назначений.</p>';
  }
  return "";
}

function relatedLinks(r) {
  const alternatives = byRecipe.get(r.recipe).filter(x => x.station!==r.station);
  if (!alternatives.length) return "";
  const buttons = alternatives.map(x => {
    const state = x.newUser ? (x.oldUser ? "есть" : "добавлено") : (x.oldUser ? "убрано" : "нет");
    return '<button data-link="'+html(x.station)+'" data-recipe="'+html(x.recipe)+'">'
      +html(benchLabel(x.station))+" · "+state+"</button>";
  }).join("");
  return '<details class="links"><summary>Другие станки для этого рецепта · '
    +fmt(alternatives.length)+'</summary>'+buttons+"<small>Переход покажет этот рецепт без остальных фильтров.</small></details>";
}
function card(r) {
  const station = selected ? "" : '<button class="where" data-bench="'+html(r.station)+'">'
    +html(benchLabel(r.station))+" ↗</button>";
  const tone = decisionColors.get(r.decision) || "";
  const badge = r.decision ? '<span class="badge '+tone+'">'+html(r.decision)+"</span>" : "";
  const note = r.comment ? '<p class="note'+(discussed(r)?" asking":"")+'">'+html(r.comment)+"</p>" : "";
  const before = r.oldUser ? "есть" : "нет";
  const after = r.newUser ? "есть" : "нет";
  const result = changed(r) ? (r.newUser ? "now" : "was") : "";
  const cost = r.inputs.length <= 145 ? html(r.inputs || "Не указаны")
    : '<details><summary>'+html(r.inputs.slice(0,104))+'… Показать всё</summary>'+html(r.inputs)+'</details>';
  return '<article>'+station+'<div class="between"><div><h3>'+html(r.recipeName)
    +'</h3><code>'+html(r.recipe)+'</code></div>'+badge+'</div>'
    +'<div class="state"><span>До · '+before+'</span><span aria-hidden="true">→</span>'
    +'<strong class="'+result+'">После · '+after+'</strong></div>'+route(r)
    +'<dl><dt>Результат</dt><dd>'+html(r.product || "Не указан")+'</dd>'
    +'<dt>Материалы</dt><dd>'+cost+'</dd>'
    +'<dt>Исследования</dt><dd>'+html(r.research || "Не указаны")+'</dd></dl>'
    +note+relatedLinks(r)+'</article>';
}
function appendPage() {
  const end = Math.min(shown+pageSize,visible.length);
  $("cards").insertAdjacentHTML("beforeend",visible.slice(shown,end).map(card).join(""));
  shown = end;
  $("more").hidden = shown >= visible.length;
  print("more","Показать ещё · осталось "+fmt(visible.length-shown));
}

function chips(items) {
  $("chips").innerHTML = items.filter(Boolean).map(s => "<span>"+html(s)+"</span>").join("");
}
function updatePanel() {
  const index = matching.findIndex(b => b.key === selected);
  const b = byStation.get(selected);
  visible = selected ? filtered.filter(r => r.station === selected) : filtered;
  const n = matching.length;
  print("position", !n ? "0 / 0" : (index<0?"—":fmt(index+1))+" / "+fmt(n));
  $("prev").disabled = $("next").disabled = n === 0 || (n===1 && index===0);
  print("menuTitle",narrow.matches && b ? "Станок · "+benchLabel(b.key) : "Выбрать станок · "+fmt(n));
  $("all").setAttribute("aria-pressed",String(!b));
  if (b) {
    print("kind",b.group);
    print("title",b.name);
    print("role",b.role ? b.role+" · "+b.key : b.key);
    chips(["До "+fmt(b.before)+" → После "+fmt(b.after),
      b.added && "Добавлено "+fmt(b.added), b.removed && "Убрано "+fmt(b.removed),
      "По фильтру "+fmt(visible.length)+" из "+fmt(b.rows.length)]);
  } else {
    print("kind","Справочник производства");
    print("title",filtered.length===rows.length?"Все станки":"Результаты поиска");
    print("role","Каждая карточка связывает рецепт с одним станком. Название станка открывает его список. Стрелки переключают станки в пределах выборки.");
    chips(["Назначений до "+fmt(sizeIf(visible,r=>r.oldUser===1)),
      "После "+fmt(sizeIf(visible,contains)), "К обсуждению "+fmt(unique(visible.filter(discussed)))]);
  }
  $("cards").innerHTML = "";
  shown = 0;
  appendPage();
  if (!visible.length) {
    $("cards").innerHTML = '<div class="empty"><h3>Совпадений нет</h3>'
      +'<p class="muted">Уберите часть слов или измените фильтры.</p>'
      +'<button data-reset>Сбросить фильтры</button></div>';
  }
}
function selectBench(key, navigate=false) {
  selected = key;
  updatePanel();
  const roster = $("roster");
  for (const button of roster.children) {
    const active = selected === button.dataset.bench;
    button.setAttribute("aria-pressed",String(active));
    if (active) {
      const area = roster.getBoundingClientRect();
      const bounds = button.getBoundingClientRect();
      if (bounds.top<area.top || bounds.bottom>area.bottom) {
        roster.scrollTop += bounds.top-area.top-(area.height-bounds.height)/2;
      }
    }
  }
  if (navigate) {
    if (narrow.matches) $("menu").open = false;
    if ($("panel").getBoundingClientRect().top<0) $("panel").scrollIntoView({block:"start"});
  }
}
function browse(step) {
  const count = matching.length;
  if (!count) return;
  const index = matching.findIndex(b=>b.key===selected);
  const next = index<0 ? (step>0 ? 0 : count-1) : (index+step+count)%count;
  selectBench(matching[next].key,true);
}
function filter(target="") {
  const text = normalize($("query").value.trim());
  const exact = text.startsWith("#");
  const words = text.split(/\s+/).filter(Boolean);
  const group = $("group").value, decision = $("decision").value, field = $("field").value;
  const status = statuses.get($("status").value);
  const counts = new Map();
  filtered = rows.filter(r => {
    if (group && r.group!==group || decision && r.decision!==decision || !status(r)) return false;
    if (exact ? normalize(r.recipe)!==text.slice(1) : !words.every(w => r.search[field].includes(w))) return false;
    counts.set(r.station, (counts.get(r.station)||0)+1);
    return true;
  });
  matching = stations.filter(b => counts.has(b.key));
  print("counts","Станков "+fmt(matching.length)+" из "+fmt(stations.length)
    +" · Рецептов "+fmt(unique(filtered))+" · Назначений "+fmt(filtered.length));
  $("all").innerHTML = "<span>Все результаты</span><small>"+fmt(filtered.length)+"</small>";
  $("roster").innerHTML = matching.map(b =>
    '<button class="station" data-bench="'+html(b.key)+'" title="'+html(b.key)+'"><span>'
    +html(benchLabel(b.key))+'</span><small>'+fmt(counts.get(b.key))+'</small></button>').join("");
  $("roster").scrollTop = 0;
  selectBench(counts.has(target) ? target : "");
}
function reset(query="", target="") {
  for (const key of ["group","decision","status","field"]) $(key).selectedIndex = 0;
  $("query").value = query;
  filter(target);
}
$("query").addEventListener("input",()=>filter());
for (const key of ["field","group","decision","status"]) $(key).addEventListener("change",()=>filter(selected));
$("reset").onclick = () => reset();
$("all").onclick = () => selectBench("",true);
$("prev").onclick = () => browse(-1);
$("next").onclick = () => browse(1);
$("more").onclick = appendPage;
document.addEventListener("click",event => {
  const button = event.target.closest("button");
  if (!button) return;
  const data = button.dataset;
  if (data.bench) selectBench(data.bench,true);
  if (data.reset!==undefined) reset();
  if (data.link) {
    reset("#"+data.recipe,data.link);
    $("panel").scrollIntoView({block:"start"});
  }
});
document.addEventListener("keydown",event => {
  if (event.ctrlKey || event.altKey || event.metaKey || event.isComposing) return;
  if (event.key==="Escape" && $("query").value) {
    event.preventDefault();
    $("query").value = "";
    filter();
  }
  if (event.target.matches("input,select,textarea")) return;
  if (event.key==="/") {
    event.preventDefault();
    $("query").focus();
    $("query").select();
  }
});
$("menu").open = !narrow.matches;
narrow.addEventListener("change",() => {
  $("menu").open = !narrow.matches;
  updatePanel();
});
filter();
</script>
</body>
</html>
"""


def main():
    parser = argparse.ArgumentParser(description="Собрать автономный справочник HSK из Workshop.csv")
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    if args.source.resolve() == args.output.resolve():
        parser.error("Укажите другой путь для HTML")
    with args.source.open(encoding="utf-8-sig", newline="") as stream:
        page = render(stream)
    args.output.write_text(page, encoding="utf-8")
    print(args.output)


if __name__ == "__main__":
    main()
