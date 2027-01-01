// Run the actual inline script against an in-memory document with no external resources.
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const html = fs.readFileSync(path.join(__dirname, "..", "Workshop.html"), "utf8");
const fields = new Map();
for (const [, id] of html.matchAll(/ id="([a-zA-Z]+)"/g)) {
  fields.set(id, {
    children: [], value: id === "field" ? "any" : "",
    getBoundingClientRect() { return {top: 10, bottom: 500}; },
    addEventListener(){}, setAttribute(){}, add(){}, scrollIntoView(){},
    insertAdjacentHTML(where, text){ this.innerHTML += text; }
  });
}
fields.get("source").textContent = html.match(/id="source">([\s\S]*?)<\/script>/)[1];
const context = vm.createContext({
  document: { getElementById: name => fields.get(name), addEventListener(){} },
  Option: class {}, matchMedia: () => ({matches:false, addEventListener(){}})
});
vm.runInContext(html.match(/<script>([\s\S]+?)<\/script>/)[1], context, {timeout: 3000});
const query = code => vm.runInContext(code, context, {timeout: 3000});
const test = require("node:assert/strict");
test.equal(query("stations.length"), 92);
test.equal(query("unique(rows.filter(contains))"), 1298);
test.equal(fields.get("changes").textContent, "38");
for (const recipe of ["Make_Bow_Compound", "Make_Crossbow_Compound"]) {
  test.equal(query(`rows.filter(r=>r.recipe==="${recipe}" && contains(r)).map(r=>r.station).join(",")`), "WeaponCraftingWorkTable");
}
test.equal(fields.get("review").textContent, "84");
test.equal(query('selectBench("TableMachining"); visible.filter(contains).length'), 15);
test.equal(query('$("field").value="product"; reset("бензопила"); unique(visible)'), 1);
test.equal(query('reset("#Make_PEMC_Tool_Chainsaw"); visible.filter(contains).length'), 2);
test.equal(query('$("status").value="after"; $("field").value="inputs"; $("query").value="водоросли"; filter(); visible.some(r=>r.recipe==="CookMealSimple")'), true);
test.equal(query('browse(1); selected.length > 0'), true);
test.equal(query('html("<script>")'), "&lt;script&gt;");
console.log("OK. Counts, transfers, exact and ingredient search, navigation and escaping.");
