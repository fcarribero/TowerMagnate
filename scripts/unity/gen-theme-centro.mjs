// Builds Ui/Resources/ThemeCentro/centro-map.uss, the color pass of the Centro de control concept.
// It reads every USS file the base theme imports and repeats each rule that sets a color from
// tokens.uss, with the color mapped to the concept's tokens (centro-tokens.uss). Borders drawn in
// ink become a raised or sunken bevel. centro.uss holds the changes made by hand and loads last.
// Usage: node scripts/unity/gen-theme-centro.mjs
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../apps/unity/Assets/TowerMagnate/Ui/Resources');
const theme = fs.readFileSync(path.join(root, 'TowerMagnateTheme.tss'), 'utf8');
const files = [...theme.matchAll(/@import url\("(Uss\/[^"]+)"\)/g)].map(m => m[1]).filter(f => !f.endsWith('tokens.uss'));

const COLOR = { ink: 'text', paper: 'text-bright', muted: 'muted', yellow: 'amber', red: 'red', green: 'green', blue: 'info', field: 'text-bright', 'paper-shade': 'muted', rule: 'line', 'ruler-number': 'text-bright' };
const BACK = { paper: 'face', 'paper-shade': 'face-dark', field: 'field', ink: 'sel', yellow: 'sel', blue: 'title', green: 'title', red: 'red-bg', muted: 'face-dark', rule: 'line', scrim: 'scrim' };
const BORDER = { blue: 'focus', rule: 'line', red: 'red', yellow: 'amber', green: 'green' };
const TINT = { ink: 'text', yellow: 'text-bright', field: 'field', paper: 'text-bright' };
const CHART = { ink: 'led', red: 'amber', rule: 'line', blue: 'green' };

// Backgrounds whose role differs from the token's usual one.
const BACK_BY_SELECTOR = [
  [/tm-cross\b|zoom-bar|price-tile__mark|goals__bullet/, 'text'],
  [/tm-shadowed__shadow|music__shadow/, 'shadow'],
  [/news-line-slot|tm-news__button|finance__balance|topbar__logo\b|dialog__deadline|avisos__stamp|topbar__money\b|topbar__alert--offline/, 'led'],
  [/buildbar__fixed\b|tm-unit__chip/, 'face-dark'],
  [/buildbar__row\b/, 'well'],
  [/next-star-fill/, 'green'],
  [/tm-slider[^,]*dragger/, 'text'],
  [/tm-unit--warn/, 'amber-bg'],
];

const SUNKEN = /input|field|checkmark|scroller|tracker|tm-scroll\b|buildbar__row\b|next-star\b|chart|plot|--current|--active|--selected|--open|--chosen|--on\b|:active|:checked/;

const v = name => `var(--cc-${name})`;
const out = [];
for (const file of files) {
  const text = fs.readFileSync(path.join(root, file), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');
  const rules = [];
  for (const m of text.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
    const selector = m[1].trim().replace(/\s+/g, ' ');
    if (selector.startsWith(':root')) continue;
    const decls = m[2].split(';').map(d => d.trim()).filter(Boolean).map(d => { const i = d.indexOf(':'); return [d.slice(0, i).trim(), d.slice(i + 1).trim()]; });
    const sideOnly = !decls.some(([p]) => p === 'border-width' || p === 'border') && decls.some(([p]) => /^border-(top|bottom|left|right)-width$/.test(p));
    const mapped = [];
    for (const [prop, value] of decls) {
      const t = value.match(/^var\(--(?:obra|tm)-([a-z-]+)\)$/);
      if (!t) continue;
      const tok = t[1];
      if (prop === 'color' && COLOR[tok]) mapped.push(`color: ${v(COLOR[tok])}`);
      else if (prop === 'background-color') {
        const special = (tok === 'ink' || tok === 'yellow') && BACK_BY_SELECTOR.find(([re]) => re.test(selector));
        if (special) mapped.push(`background-color: ${v(special[1])}`);
        else if (BACK[tok]) mapped.push(`background-color: ${v(BACK[tok])}`);
      }
      else if (prop === 'border-color' || /^border-(top|bottom|left|right)-color$/.test(prop)) {
        if (tok === 'ink') {
          if (prop !== 'border-color' || sideOnly) mapped.push(`${prop}: ${v('line-dark')}`);
          else mapped.push('@BEVEL');
        }
        else if (BORDER[tok]) mapped.push(`${prop}: ${v(BORDER[tok])}`);
      }
      else if (prop === '-unity-background-image-tint-color' && TINT[tok]) mapped.push(`${prop}: ${v(TINT[tok])}`);
      else if (prop === '--stripe-color' || prop === '--stripe-gap-color') mapped.push(`${prop}: ${v({ yellow: 'amber', ink: 'led', paper: 'face', 'paper-shade': 'face-dark' }[tok] ?? 'face')}`);
      else if (prop.startsWith('--chart-') && CHART[tok]) mapped.push(`${prop}: ${v(CHART[tok])}`);
    }
    if (!mapped.length) continue;
    const emit = (sel, list) => rules.push(`${sel} {\n    ${list.join(';\n    ')};\n}`);
    if (!mapped.includes('@BEVEL')) { emit(selector, mapped); continue; }
    // A bevel is raised or sunken by state, so a selector list is split into the two groups.
    const bevel = sunk => sunk
      ? [`border-top-color: ${v('bevel-dark')}`, `border-left-color: ${v('bevel-dark')}`, `border-bottom-color: ${v('bevel-light')}`, `border-right-color: ${v('bevel-light')}`]
      : [`border-top-color: ${v('bevel-light')}`, `border-left-color: ${v('bevel-light')}`, `border-bottom-color: ${v('bevel-dark')}`, `border-right-color: ${v('bevel-dark')}`];
    const parts = selector.split(',').map(p => p.trim());
    for (const sunk of [false, true]) {
      const group = parts.filter(p => SUNKEN.test(p) === sunk);
      if (group.length) emit(group.join(', '), mapped.flatMap(d => (d === '@BEVEL' ? bevel(sunk) : [d])));
    }
  }
  if (rules.length) out.push(`/* ${file} */\n` + rules.join('\n'));
}
const header = '/* Made by scripts/unity/gen-theme-centro.mjs from the base theme. Do not edit; run the script again. */\n';
fs.writeFileSync(path.join(root, 'ThemeCentro', 'centro-map.uss'), header + out.join('\n\n') + '\n');
console.log('centro-map.uss:', out.length, 'files,', out.join('').split('{').length - 1, 'rules');
