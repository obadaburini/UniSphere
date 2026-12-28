// Render locally: NODE_PATH must resolve @viz-js/viz@3.31.0 and sharp.
// No application startup, database connection, or schema upload is performed.
const fs = require('node:fs');
const path = require('node:path');
const { instance } = require('@viz-js/viz');
const sharp = require('sharp');
const schema = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'schema.json'), 'utf8'));
const q = JSON.stringify;
const html = s => s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');
const groups = {
  overview: schema.tables.map(t => t.name),
  full: schema.tables.map(t => t.name),
  identity: schema.tables.filter(t => t.name.startsWith('AspNet') || t.name === 'EmailOtpChallenges').map(t => t.name),
  campus: schema.tables.filter(t => t.name.startsWith('Campus') || t.name.startsWith('Building')).map(t => t.name),
  'lost-and-found': ['AspNetUsers', 'LostAndFoundItems', 'SecurityOffices'],
  maintenance: ['AspNetUsers', 'Buildings', 'MaintenanceReports', 'MaintenanceReportNotes', 'MaintenanceReportPhotos', 'MaintenanceStatusHistory', 'MaintenanceNotifications'],
};

async function main() {
  const viz = await instance();
  const manifest = [];
  for (const [name, names] of Object.entries(groups)) {
    const tables = schema.tables.filter(t => names.includes(t.name));
    const overview = name === 'overview';
    const selections = new Map();
    const lines = ['graph Chen {',
      'graph [layout=dot, rankdir=LR, nodesep="0.6", ranksep="0.75", splines=polyline, pack=true, bgcolor="white", pad="0.5", outputorder=edgesfirst, fontname="Arial", fontsize=24, labelloc=t, label=' + q('UniSphere | Chen ERD | ' + name + '\n' + (overview ? 'All 25 tables; selected attributes' : 'All attributes of the displayed tables') + '\nEF Core model | 2026-11-04 | Not verified against a live database') + '];',
      'node [fontname="Arial", fontsize=12, style=filled, penwidth=1.1];',
      'edge [fontname="Arial", fontsize=11, color="#9aa2ad", penwidth=1.1, len=1.5];'];
    let attributeCount = 0, relationshipCount = 0;
    for (const t of tables) {
      const selected = overview ? t.columns.filter(c => t.primaryKey.includes(c.name) || ['Name', 'FullName', 'Status', 'Code', 'Purpose', 'Title', 'Latitude', 'Longitude'].includes(c.name)).slice(0, 4) : t.columns;
      selections.set(t.name, selected);
      const rows = Math.ceil(Math.ceil(selected.length / 2) / 3);
      const height = Math.max(170, 100 + rows * 120);
      // Reserve a compact block for each entity; render its attributes inside it.
      lines.push(`${q(t.name)} [shape=box, label=${q(t.name)}, width=9.2, height=${height / 72}, fixedsize=true, fillcolor=white, color=white];`);
      for (const c of selected) {
        const id = t.name + '__' + c.name;
        const pk = t.primaryKey.includes(c.name);
        const fk = t.foreignKeys.some(f => f.columns.includes(c.name));
        const text = html(c.name) + (fk ? ' [FK]' : '');
        attributeCount++;
      }
    }
    for (const t of tables) for (const fk of t.foreignKeys) {
      if (!names.includes(fk.targetTable)) continue;
      const id = 'relation_' + relationshipCount++;
      const optional = fk.columns.some(col => t.columns.find(c => c.name === col).nullable);
      const label = fk.columns.join(' / ').replace(/([a-z])([A-Z])/g, '$1\n$2');
      lines.push(`${q(id)} [shape=diamond, label=${q(label)}, fillcolor="#242629", color="#242629", fontcolor=white, fontsize=11, margin="0.08,0.06", tooltip=${q(t.name + '.' + fk.columns.join(',') + ' -> ' + fk.targetTable + '.' + fk.targetColumns.join(',') + ' | ' + fk.deleteBehavior)}];`);
      lines.push(`${q(fk.targetTable)}:e -- ${q(id)}:w [taillabel=${q(optional ? '0..1' : '1')}, labeldistance=2.2, color="#697280", penwidth=1.5];`);
      lines.push(`${q(id)}:e -- ${q(t.name)}:w [headlabel="0..N", labeldistance=2.2, color="#697280", penwidth=1.5];`);
    }
    lines.push('}');
    const dot = lines.join('\n') + '\n';
    fs.writeFileSync(path.join(__dirname, name + '.dot'), dot);
    let svg = viz.renderString(dot, { engine: 'dot', format: 'svg' });
    const layout = viz.renderJSON(dot, { engine: 'dot' });
    for (const t of tables) {
      const node = layout.objects.find(n => n.name === t.name);
      const [cx, py] = node.pos.split(',').map(Number), cy = -py;
      const fields = selections.get(t.name), split = Math.ceil(fields.length / 2);
      const boxWidth = Math.max(210, t.name.length * 9 + 30);
      let spokes = '', attributes = '';
      fields.forEach((c, i) => {
        const above = i < split, index = above ? i : i - split;
        const sideCount = above ? split : fields.length - split;
        const row = Math.floor(index / 3), inRow = Math.min(3, sideCount - row * 3);
        const x = cx + ((index % 3) - (inRow - 1) / 2) * 210;
        const y = cy + (above ? -1 : 1) * (76 + row * 60);
        const pk = t.primaryKey.includes(c.name), fk = t.foreignKeys.some(f => f.columns.includes(c.name));
        const words = c.name.replace(/([a-z])([A-Z])/g, '$1 $2').split(' ');
        const chunks = [];
        for (const word of words) {
          if (!chunks.length || (chunks.at(-1).length + word.length > 20)) chunks.push(word);
          else chunks[chunks.length - 1] += word;
        }
        if (fk) chunks[chunks.length - 1] += ' [FK]';
        spokes += `<line x1="${cx}" y1="${cy + (above ? -22 : 22)}" x2="${x}" y2="${y + (above ? 20 : -20)}" stroke="#a5acb7" stroke-width="1.1"/>`;
        attributes += `<g><title>${html(t.name + '.' + c.name + ' | ' + c.type + (c.nullable ? ' | NULL allowed' : ' | NOT NULL'))}</title><ellipse cx="${x}" cy="${y}" rx="98" ry="23" fill="#5ce69a"/><text x="${x}" y="${y - (chunks.length - 1) * 7 + 4}" text-anchor="middle" font-family="Arial" font-size="12" fill="#102a20"${pk ? ' text-decoration="underline"' : ''}>${chunks.map((s, j) => `<tspan x="${x}" dy="${j ? 14 : 0}">${html(s)}</tspan>`).join('')}</text></g>`;
      });
      const drawing = `<g class="node entity"><title>${t.name}</title><line x1="${cx - 331.2}" y1="${cy}" x2="${cx + 331.2}" y2="${cy}" stroke="#697280" stroke-width="1.5"/>${spokes}${attributes}<rect x="${cx - boxWidth / 2}" y="${cy - 22}" width="${boxWidth}" height="44" fill="#568fff"/><text x="${cx}" y="${cy + 5}" font-family="Arial" font-size="16" fill="white" text-anchor="middle">${t.name}</text></g>`;
      const escaped = t.name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
      svg = svg.replace(new RegExp('<g id="node\\d+" class="node">\\s*<title>' + escaped + '</title>[\\s\\S]*?</g>'), drawing);
    }
    fs.writeFileSync(path.join(__dirname, name + '.svg'), svg);
    await sharp(Buffer.from(svg), { limitInputPixels: false }).resize({ width: name === 'full' ? 6000 : 4200, withoutEnlargement: false }).png().toFile(path.join(__dirname, name + '.png'));
    const entry = { name, tables: tables.length, attributes: attributeCount, relationships: relationshipCount };
    manifest.push(entry);
    console.log(JSON.stringify(entry));
  }
  const full = manifest.find(m => m.name === 'full');
  if (full.tables !== 25 || full.attributes !== 173 || full.relationships !== 26) throw new Error('Schema coverage mismatch');
  fs.writeFileSync(path.join(__dirname, 'manifest.json'), JSON.stringify({ source: '../schema.json', renderer: '@viz-js/viz@3.31.0 (Graphviz ' + viz.graphvizVersion + ')', diagrams: manifest }, null, 2) + '\n');
}
main().catch(error => { console.error(error); process.exitCode = 1; });
