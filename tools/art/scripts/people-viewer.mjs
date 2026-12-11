// Writes docs/art/people-viewer.html: a page that shows how a person is built from the people
// atlas layers, with the catalog of every part and a viewer to change each part. The atlas image
// and its frame rectangles are put inside the page, so it opens from disk with no server.
import { readFileSync, writeFileSync } from 'node:fs';

const root = new URL('../../../', import.meta.url);
const png = readFileSync(new URL('assets/atlases/people.png', root)).toString('base64');
const json = JSON.parse(readFileSync(new URL('assets/atlases/people.json', root), 'utf8'));
const frames = Object.fromEntries(
  Object.entries(json.frames).map(([id, value]) => [id.replace(/^people\//, ''), [value.frame.x, value.frame.y]]),
);
const atlas = { png: `data:image/png;base64,${png}`, w: json.meta.size.w, h: json.meta.size.h, frames };
const template = readFileSync(new URL('people-viewer.template.html', import.meta.url), 'utf8');
const out = new URL('docs/art/people-viewer.html', root);
writeFileSync(out, template.replace('__ATLAS__', () => JSON.stringify(atlas)));
console.log(`wrote ${out.pathname} with ${Object.keys(frames).length} frames`);
