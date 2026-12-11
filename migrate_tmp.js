const fs = require('fs'), path = require('path');
function walk(d) { return fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? (['obj','bin'].includes(e.name) ? [] : walk(path.join(d, e.name))) : e.name.endsWith('.cs') ? [path.join(d, e.name)] : []); }
let total = 0;
const propRe = /^([ \t]*)(?:\[Reactive\]\s*)?public\s+(.+?)\s+(\w+)\s*\{\s*get;\s*(private\s+)?set;\s*\}\s*(=.*)?$/;
for (const f of walk('src/RikerCommander.ViewModels')) {
  const raw = fs.readFileSync(f);
  const bom = raw[0] === 0xEF && raw[1] === 0xBB && raw[2] === 0xBF;
  let s = raw.toString('utf8').replace(/^\uFEFF/, '');
  if (!/\[Reactive\]|ReactiveUI\.Fody/.test(s)) continue;
  const nl = s.includes('\r\n') ? '\r\n' : '\n';
  const lines = s.split(nl), out = [];
  let n = 0;
  for (let i = 0; i < lines.length; i++) {
    let l = lines[i];
    if (l.trim() === '[Reactive]') { l = l.match(/^[ \t]*/)[0] + '[Reactive] ' + lines[++i].trim(); }
    if (/^\s*\[Reactive\]/.test(l)) {
      const m = l.match(/^([ \t]*)\[Reactive\]\s*(.*)$/);
      const pm = propRe.exec(m[1] + m[2]);
      if (!pm) throw new Error(f + ': ' + l);
      const [, ind, typ, name, priv, init] = pm;
      const attr = priv ? '[Reactive(SetModifier = AccessModifier.Private)]' : '[Reactive]';
      out.push(`${ind}${attr} private ${typ} _${name[0].toLowerCase()}${name.slice(1)}${init ? ' ' + init : ';'}`);
      n++;
    } else out.push(l);
  }
  s = out.join(nl).replace('using ReactiveUI.Fody.Helpers;', 'using ReactiveUI.SourceGenerators;');
  s = s.replace(/^(\s*(?:public|internal|private|protected)(?: (?:sealed|abstract))*) class /gm, '$1 partial class ');
  total += n;
  fs.writeFileSync(f, (bom ? '\uFEFF' : '') + s);
}
console.log(total);
