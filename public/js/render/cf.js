// FileMeow — Excel conditional formatting read straight from the OOXML package.
//
// The embedded spreadsheet editor imports cells, styles, tables and filters but
// not <conditionalFormatting>. Data bars, "top 3" highlighting and text rules
// therefore disappeared in FileMeow while Excel showed them. The shell owns the
// file bytes (ctx.getBuffer), so the rules are parsed here and handed to the
// sheets chrome, which applies them to the live workbook model.
//
// Only the common rule types are mapped (data bars, colour scales, top/bottom,
// cell comparisons, text rules, formulas, duplicates); icon sets and time
// periods are reported as unsupported instead of being drawn wrongly.

const REL_NS = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships';

// Standard Excel indexed palette (first 56 entries; 64/65 are system colours).
const INDEXED = [
  '000000', 'FFFFFF', 'FF0000', '00FF00', '0000FF', 'FFFF00', 'FF00FF', '00FFFF',
  '000000', 'FFFFFF', 'FF0000', '00FF00', '0000FF', 'FFFF00', 'FF00FF', '00FFFF',
  '800000', '008000', '000080', '808000', '800080', '008080', 'C0C0C0', '808080',
  '9999FF', '993366', 'FFFFCC', 'CCFFFF', '660066', 'FF8080', '0066CC', 'CCCCFF',
  '000080', 'FF00FF', 'FFFF00', '00FFFF', '800080', '800000', '008080', '0000FF',
  '00CCFF', 'CCFFFF', 'CCFFCC', 'FFFF99', '99CCFF', 'FF99CC', 'CC99FF', 'FFCC99',
  '3366FF', '33CCCC', '99CC00', 'FFCC00', 'FF9900', 'FF6600', '666699', '969696',
];

const A1 = /^\$?([A-Za-z]{1,3})\$?(\d+)(?::\$?([A-Za-z]{1,3})\$?(\d+))?$/;

function columnIndex(letters) {
  let n = 0;
  for (const ch of letters.toUpperCase()) n = n * 26 + (ch.charCodeAt(0) - 64);
  return n - 1;
}

function parseSqref(sqref, maxRow = 1048575) {
  const out = [];
  for (const part of String(sqref || '').trim().split(/\s+/)) {
    const m = A1.exec(part);
    if (!m) continue;
    const startColumn = columnIndex(m[1]);
    const startRow = Math.max(0, Number(m[2]) - 1);
    const endColumn = m[3] ? columnIndex(m[3]) : startColumn;
    const endRow = m[4] ? Math.max(0, Number(m[4]) - 1) : Math.min(startRow, maxRow);
    if (startColumn < 0 || endColumn < startColumn) continue;
    out.push({ startRow, startColumn, endRow, endColumn });
  }
  return out;
}

function hex2(n) {
  return Math.max(0, Math.min(255, Math.round(n))).toString(16).padStart(2, '0').toUpperCase();
}

/** Excel tint: lighten/darken an RGB colour by -1..1. */
function applyTint(hex, tint) {
  if (!tint) return hex;
  const rgb = [0, 2, 4].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255);
  const hsl = (([r, g, b]) => {
    const max = Math.max(r, g, b); const min = Math.min(r, g, b);
    const l = (max + min) / 2;
    if (max === min) return [0, 0, l];
    const d = max - min;
    const s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
    let h;
    if (max === r) h = ((g - b) / d + (g < b ? 6 : 0)) / 6;
    else if (max === g) h = ((b - r) / d + 2) / 6;
    else h = ((r - g) / d + 4) / 6;
    return [h, s, l];
  })(rgb);
  const l = tint < 0 ? hsl[2] * (1 + tint) : hsl[2] * (1 - tint) + tint;
  const s = hsl[1];
  const q = l < 0.5 ? l * (1 + s) : l + s - l * s;
  const p = 2 * l - q;
  const to = (t) => {
    let x = t < 0 ? t + 1 : t > 1 ? t - 1 : t;
    if (x < 1 / 6) return p + (q - p) * 6 * x;
    if (x < 1 / 2) return q;
    if (x < 2 / 3) return p + (q - p) * (2 / 3 - x) * 6;
    return p;
  };
  return [to(hsl[0] + 1 / 3), to(hsl[0]), to(hsl[0] - 1 / 3)].map((v) => hex2(v * 255)).join('');
}

function makeColorReader() {
  // theme colours in spreadsheetML order: lt1, dk1, lt2, dk2, accent1..6, hlink, folHlink
  const theme = ['FFFFFF', '000000', 'E7E6E6', '44546A', '4472C4', 'ED7D31', 'A5A5A5', 'FFC000', '5B9BD5', '70AD47', '0563C1', '954F72'];
  const read = (el) => {
    if (!el) return null;
    const rgb = el.getAttribute('rgb');
    if (rgb && /^[0-9A-Fa-f]{6,8}$/.test(rgb)) return '#' + rgb.slice(-6).toUpperCase();
    const indexed = el.getAttribute('indexed');
    if (indexed !== null && indexed !== '' && !Number.isNaN(Number(indexed))) {
      const hex = INDEXED[Number(indexed)];
      if (hex) return '#' + hex;
    }
    const themeIdx = el.getAttribute('theme');
    if (themeIdx !== null && themeIdx !== '' && !Number.isNaN(Number(themeIdx))) {
      const base = theme[Number(themeIdx) % theme.length] || '000000';
      const tint = Number(el.getAttribute('tint') || 0);
      return '#' + applyTint(base, tint);
    }
    if (el.getAttribute('auto') === '1') return null;
    return null;
  };
  return read;
}

function parseDxfs(xml, readColor) {
  if (!xml) return [];
  const doc = new DOMParser().parseFromString(xml, 'application/xml');
  return [...doc.getElementsByTagName('dxf')].map((dxf) => {
    const out = { font: {}, fill: null };
    const fontEl = dxf.getElementsByTagName('font')[0];
    if (fontEl) {
      const onOff = (tag) => {
        const el = fontEl.getElementsByTagName(tag)[0];
        if (!el) return false;
        const v = el.getAttribute('val');
        return v !== '0' && v !== 'false';
      };
      if (onOff('b')) out.font.bold = true;
      if (onOff('i')) out.font.italic = true;
      if (onOff('strike')) out.font.strike = true;
      if (onOff('u')) out.font.underline = true;
      const colorEl = fontEl.getElementsByTagName('color')[0];
      const color = readColor(colorEl);
      if (color) out.font.color = color;
    }
    const fillEl = dxf.getElementsByTagName('fill')[0];
    if (fillEl) {
      const pattern = fillEl.getElementsByTagName('patternFill')[0];
      if (pattern) {
        const bg = pattern.getElementsByTagName('bgColor')[0];
        const fg = pattern.getElementsByTagName('fgColor')[0];
        out.fill = readColor(bg) || readColor(fg) || null;
      }
    }
    return out;
  });
}

function cfvos(el) {
  return [...el.getElementsByTagName('cfvo')].map((v) => ({
    type: v.getAttribute('type') || 'num',
    value: v.getAttribute('val'),
  }));
}

function parseSheetRules(xml, dxfs, readColor) {
  const doc = new DOMParser().parseFromString(xml, 'application/xml');
  const out = [];
  for (const block of doc.getElementsByTagName('conditionalFormatting')) {
    const ranges = parseSqref(block.getAttribute('sqref'));
    if (!ranges.length) continue;
    for (const cf of block.getElementsByTagName('cfRule')) {
      const type = cf.getAttribute('type') || '';
      const dxfId = cf.getAttribute('dxfId');
      const rule = {
        type,
        ranges,
        priority: Number(cf.getAttribute('priority') || 0),
        stopIfTrue: cf.getAttribute('stopIfTrue') === '1',
        dxf: dxfId !== null && dxfId !== '' ? dxfs[Number(dxfId)] || null : null,
      };
      const formulas = [...cf.getElementsByTagName('formula')].map((f) => (f.textContent || '').trim());
      switch (type) {
        case 'cellIs':
          rule.operator = cf.getAttribute('operator') || '';
          rule.formulas = formulas;
          break;
        case 'containsText':
        case 'notContainsText':
        case 'beginsWith':
        case 'endsWith':
          rule.operator = cf.getAttribute('operator') || type;
          rule.text = cf.getAttribute('text') || '';
          break;
        case 'containsBlanks':
        case 'notContainsBlanks':
        case 'containsErrors':
        case 'notContainsErrors':
          rule.operator = type;
          break;
        case 'expression':
          rule.formula = formulas[0] || '';
          break;
        case 'top10':
          rule.rank = Number(cf.getAttribute('rank') || 10);
          rule.percent = cf.getAttribute('percent') === '1';
          rule.bottom = cf.getAttribute('bottom') === '1';
          break;
        case 'duplicateValues':
        case 'uniqueValues':
          break;
        case 'dataBar': {
          const bar = cf.getElementsByTagName('dataBar')[0];
          if (!bar) { rule.unsupported = true; break; }
          rule.dataBar = {
            showValue: bar.getAttribute('showValue') !== '0',
            cfvo: cfvos(bar),
            color: readColor(bar.getElementsByTagName('color')[0]) || '#638EC6',
            gradient: (bar.getAttribute('gradient') || '1') !== '0',
          };
          break;
        }
        case 'colorScale': {
          const scale = cf.getElementsByTagName('colorScale')[0];
          if (!scale) { rule.unsupported = true; break; }
          rule.colorScale = {
            cfvo: cfvos(scale),
            colors: [...scale.getElementsByTagName('color')].map((c) => readColor(c)).filter(Boolean),
          };
          break;
        }
        case 'iconSet': {
          const set = cf.getElementsByTagName('iconSet')[0];
          rule.iconSet = {
            name: set?.getAttribute('iconSet') || '3TrafficLights1',
            showValue: set?.getAttribute('showValue') !== '0',
            cfvo: set ? cfvos(set) : [],
          };
          break;
        }
        default:
          rule.unsupported = true;
      }
      out.push(rule);
    }
  }
  out.sort((a, b) => a.priority - b.priority);
  return out;
}

/**
 * Read the workbook's conditional formatting.
 * @returns {Promise<{activeSheet: string|null, sheets: Array<{name: string, rules: any[]}>}>}
 */
export async function readWorkbookConditionalFormatting(ctx) {
  const empty = { activeSheet: null, sheets: [] };
  const buf = await ctx.getBuffer();
  if (!buf) return empty;
  const { unzipSync, strFromU8 } = await import('../../vendor/fflate/browser.js');
  let files;
  try {
    files = unzipSync(new Uint8Array(buf));
  } catch {
    return empty;
  }
  const read = (path) => (files[path] ? strFromU8(files[path]) : null);
  const parser = new DOMParser();
  const workbookXml = read('xl/workbook.xml');
  if (!workbookXml) return empty;
  const workbook = parser.parseFromString(workbookXml, 'application/xml');
  const readColor = makeColorReader();
  const dxfs = parseDxfs(read('xl/styles.xml'), readColor);

  const rels = new Map();
  const relsXml = read('xl/_rels/workbook.xml.rels');
  if (relsXml) {
    for (const rel of parser.parseFromString(relsXml, 'application/xml').getElementsByTagName('Relationship')) {
      rels.set(rel.getAttribute('Id'), rel.getAttribute('Target') || '');
    }
  }

  const sheets = [];
  for (const sheet of workbook.getElementsByTagName('sheet')) {
    const name = sheet.getAttribute('name') || '';
    const rid = sheet.getAttributeNS(REL_NS, 'id') || sheet.getAttribute('r:id');
    let target = rels.get(rid) || '';
    if (!target) continue;
    target = target.replace(/^\/+/, '');
    const path = target.startsWith('xl/') ? target : 'xl/' + target;
    const xml = read(path);
    if (!xml) continue;
    if (!/<conditionalFormatting[\s>]/.test(xml)) continue;
    const rules = parseSheetRules(xml, dxfs, readColor);
    if (rules.length) sheets.push({ name, rules });
  }

  let activeSheet = null;
  const view = workbook.getElementsByTagName('workbookView')[0];
  const activeTab = Number(view?.getAttribute('activeTab') || 0);
  const sheetEls = [...workbook.getElementsByTagName('sheet')];
  if (sheetEls[activeTab]) activeSheet = sheetEls[activeTab].getAttribute('name');
  return { activeSheet, sheets };
}
