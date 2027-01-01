const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),assert=require("node:assert/strict");
const html=fs.readFileSync(path.join(__dirname,"..","SeedMap.html"),"utf8");
class Element {
  children=[];dataset={};value="";
  add(el){this.children.push(el)}
  append(...args){this.children.push(...args)}
  replaceChildren(...args){this.children=args}
  setAttribute(){}
}
const fields={};
for(const [,key] of html.matchAll(/ id="([a-z]+)"/g))fields[key]=new Element();
fields.limit.value="10";
fields.data.textContent=html.match(/<script id="data".*?>(.*?)<\/script>/s)[1];
const context=vm.createContext({document:{getElementById:name=>fields[name],createElement:()=>new Element(),
    querySelectorAll:()=>[...fields.matrix.children,...fields.outside.children].filter(x=>x.dataset.box!=null)},
  Option:class{constructor(t){this.textContent=t}}});
const run=code=>vm.runInContext(code,context,{timeout:1000});
run(html.match(/<script>(.*?)<\/script>/s)[1]);
assert.equal(fields.crop.children.length,29);
assert.equal(run("document.querySelectorAll().length"),82);
assert.equal(run('boxes.filter(b=>picks(b).length).length'),42);
for(const [v,count] of [["8",84],["6",184],["9",40]]){
 fields.limit.value=v;fields.limit.onchange();assert(fields.impact.textContent.includes(String(count)));
}
for(const option of fields.crop.children) {
 fields.crop.value=option.textContent;fields.crop.onchange();
 assert(run("boxes.filter(b=>picks(b).length).length")>0);
}
fields.outside.children[0].onclick();
assert(fields.title.textContent.includes("173"));
fields.reset.onclick();
assert.equal(fields.limit.value,"10");
console.log("OK. All 82 boxes, 29 filters, capacity, details and reset.");
