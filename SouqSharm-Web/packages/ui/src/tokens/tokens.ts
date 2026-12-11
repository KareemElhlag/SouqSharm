/**
 * The single source of brand values. Everything else (CSS variables, Tailwind theme, components) reads from here.
 * Brand colours come from the new Souq Sharm brand guide only: blue #093C95 primary, orange #E85109 accent.
 * Status colours are separate from brand colours on purpose, so "danger" never looks like "brand".
 */
export const brand = {
  primary: '#093C95',
  primaryHover: '#072F76',
  accent: '#E85109',
} as const;

export const neutral = {
  background: '#FFFFFF',
  surface: '#FFFFFF',
  surfaceMuted: '#F3F5F9',
  /** Decorative separators only (1.47:1 on white). Never the only edge of an input. */
  border: '#D0D5DD',
  /** Edges of inputs and other controls (3:1 against white and surfaceMuted). */
  borderStrong: '#778196',
  text: '#111827',
  textMuted: '#4B5563',
} as const;

export const status = {
  success: { fg: '#1B6B34', bg: '#E6F4EA', solid: '#1B6B34', onSolid: '#FFFFFF' },
  warning: { fg: '#7A4B00', bg: '#FFF3D1', solid: '#7A4B00', onSolid: '#FFFFFF' },
  danger: { fg: '#B42318', bg: '#FDECEA', solid: '#B42318', onSolid: '#FFFFFF' },
  info: { fg: '#0B5C8F', bg: '#E5F1FA', solid: '#0B5C8F', onSolid: '#FFFFFF' },
} as const;

/**
 * Derived from the accent. Orange #E85109 is 3.74:1 on white: enough for large text and UI edges, not for body text.
 * - accentForeground: text on an accent fill (dark, 4.74:1).
 * - accentText: accent used as text colour on white (5.71:1).
 */
export const accentDerived = {
  accentForeground: '#111827',
  accentText: '#B3410A',
} as const;

/**
 * Colours read from the storefront reference image (pixel samples) and kept next to the two brand colours.
 * highlight (yellow) is the call-to-action colour on dark navy and on photos; onHighlight is dark because yellow is 1.67:1 with white.
 * navyDeep and navyMid are the dark footer and the trust bar.
 */
export const reference = {
  highlight: '#FDBE2C',
  onHighlight: '#111827',
  navyDeep: '#012A50',
  navyMid: '#276DAC',
  onNavy: '#FFFFFF',
} as const;

/**
 * Colour roles from the reference that need a fill, a tint and a text colour.
 * swatch: the sampled colour, for large shapes, icons and edges (never small text).
 * solid with onSolid: a filled button or badge that reaches 4.5:1. tint with text: a quiet badge or panel.
 */
export const roles = {
  offer: {
    swatch: '#F5243E',
    solid: '#D91E36',
    onSolid: '#FFFFFF',
    tint: '#FDE8EB',
    text: '#9A1A2B',
  },
  fresh: {
    swatch: '#3CA948',
    solid: '#1F7A2E',
    onSolid: '#FFFFFF',
    tint: '#E8F5EA',
    text: '#1F6B2B',
  },
  career: {
    swatch: '#53206F',
    solid: '#53206F',
    onSolid: '#FFFFFF',
    tint: '#F1E8F6',
    text: '#53206F',
  },
  sky: {
    swatch: '#0290EB',
    solid: '#0B6FB8',
    onSolid: '#FFFFFF',
    tint: '#E3F2FD',
    text: '#0A6BB0',
  },
} as const;

export const colors = {
  ...brand,
  primaryForeground: '#FFFFFF',
  ...accentDerived,
  ...neutral,
  ...reference,
  focusRing: brand.primary,
} as const;

export const radius = { sm: '4px', md: '6px', lg: '8px', xl: '12px' } as const;

/** Elevation: cards sit on the page, raised layers (menus, tooltips) float, overlays (dialogs) cover it. */
export const shadow = {
  card: '0 1px 2px rgb(16 24 40 / 0.06), 0 1px 3px rgb(16 24 40 / 0.1)',
  raised: '0 4px 8px -2px rgb(16 24 40 / 0.12), 0 2px 4px -2px rgb(16 24 40 / 0.08)',
  overlay: '0 20px 24px -4px rgb(16 24 40 / 0.16), 0 8px 8px -4px rgb(16 24 40 / 0.08)',
} as const;

/** Stacking order of floating layers, so a menu opened inside a dialog stays above it. */
export const layer = { raised: '40', overlay: '50', floating: '60' } as const;

/** Inner spacing shared by Card, Dialog and EmptyState. */
export const space = { card: '1rem', cardWide: '1.5rem', section: '1.5rem' } as const;

/** Heading sizes. Body text stays the Tailwind default (text-sm / text-base). */
export const typeScale = {
  caption: { size: '0.75rem', line: '1rem' },
  heading: { size: '1.125rem', line: '1.75rem' },
  title: { size: '1.5rem', line: '2rem' },
  display: { size: '2.25rem', line: '2.5rem' },
} as const;

/** Where the layout changes. 768 is also where touch-size controls become compact. */
export const breakpoints = { sm: 640, md: 768, lg: 1024, xl: 1280 } as const;

/** Control heights: compact on desktop, 44px touch target below 768px. */
export const controlHeight = { desktop: '2.5rem', touch: '2.75rem' } as const;

export const fontFamily = {
  /** Montserrat Light/ExtraBold are the Latin brand faces. Files are not supplied yet, so the fallbacks do the work. */
  latin: '"Montserrat", "Segoe UI", system-ui, sans-serif',
  /** Temporary Arabic stack until a font is chosen. */
  arabic: '"Segoe UI", Tahoma, "Noto Sans Arabic", system-ui, sans-serif',
} as const;

/** A text/background pair and the contrast ratio it has to reach (WCAG AA: 4.5 normal text, 3 large text and UI). */
export type ContrastPair = {
  readonly name: string;
  readonly fg: string;
  readonly bg: string;
  readonly min: 3 | 4.5;
};

export const contrastPairs: readonly ContrastPair[] = [
  { name: 'text on background', fg: colors.text, bg: colors.background, min: 4.5 },
  { name: 'text on surfaceMuted', fg: colors.text, bg: colors.surfaceMuted, min: 4.5 },
  { name: 'textMuted on background', fg: colors.textMuted, bg: colors.background, min: 4.5 },
  { name: 'textMuted on surfaceMuted', fg: colors.textMuted, bg: colors.surfaceMuted, min: 4.5 },
  { name: 'primary text on background', fg: colors.primary, bg: colors.background, min: 4.5 },
  { name: 'primary text on surfaceMuted', fg: colors.primary, bg: colors.surfaceMuted, min: 4.5 },
  {
    name: 'primaryForeground on primary',
    fg: colors.primaryForeground,
    bg: colors.primary,
    min: 4.5,
  },
  {
    name: 'primaryForeground on primaryHover',
    fg: colors.primaryForeground,
    bg: colors.primaryHover,
    min: 4.5,
  },
  { name: 'accentForeground on accent', fg: colors.accentForeground, bg: colors.accent, min: 4.5 },
  { name: 'accentText on background', fg: colors.accentText, bg: colors.background, min: 4.5 },
  { name: 'accent edge on background (UI)', fg: colors.accent, bg: colors.background, min: 3 },
  {
    name: 'borderStrong on background (UI)',
    fg: colors.borderStrong,
    bg: colors.background,
    min: 3,
  },
  {
    name: 'borderStrong on surfaceMuted (UI)',
    fg: colors.borderStrong,
    bg: colors.surfaceMuted,
    min: 3,
  },
  { name: 'focusRing on background (UI)', fg: colors.focusRing, bg: colors.background, min: 3 },
  { name: 'focusRing on surfaceMuted (UI)', fg: colors.focusRing, bg: colors.surfaceMuted, min: 3 },
  { name: 'onHighlight on highlight', fg: colors.onHighlight, bg: colors.highlight, min: 4.5 },
  { name: 'highlight on navyDeep', fg: colors.highlight, bg: colors.navyDeep, min: 4.5 },
  { name: 'onNavy on navyDeep', fg: colors.onNavy, bg: colors.navyDeep, min: 4.5 },
  { name: 'onNavy on navyMid', fg: colors.onNavy, bg: colors.navyMid, min: 4.5 },
  ...(['offer', 'fresh', 'career', 'sky'] as const).flatMap((key) => [
    {
      name: `${key} solid with onSolid`,
      fg: roles[key].onSolid,
      bg: roles[key].solid,
      min: 4.5 as const,
    },
    {
      name: `${key} text on its tint`,
      fg: roles[key].text,
      bg: roles[key].tint,
      min: 4.5 as const,
    },
    {
      name: `${key} text on background`,
      fg: roles[key].text,
      bg: colors.background,
      min: 4.5 as const,
    },
    {
      name: `${key} swatch edge on background (UI)`,
      fg: roles[key].swatch,
      bg: colors.background,
      min: 3 as const,
    },
  ]),
  ...(['success', 'warning', 'danger', 'info'] as const).flatMap((key) => [
    { name: `${key} text on its tint`, fg: status[key].fg, bg: status[key].bg, min: 4.5 as const },
    {
      name: `${key} text on background`,
      fg: status[key].fg,
      bg: colors.background,
      min: 4.5 as const,
    },
    {
      name: `${key} solid with onSolid`,
      fg: status[key].onSolid,
      bg: status[key].solid,
      min: 4.5 as const,
    },
  ]),
];

/** WCAG 2.x relative luminance and contrast ratio. */
export function contrastRatio(foreground: string, background: string): number {
  const [a, b] = [luminance(foreground), luminance(background)].sort((x, y) => y - x) as [
    number,
    number,
  ];
  return (a + 0.05) / (b + 0.05);
}

function luminance(hex: string): number {
  const value = Number.parseInt(hex.slice(1), 16);
  const channel = (shift: number) => {
    const c = ((value >> shift) & 255) / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(16) + 0.7152 * channel(8) + 0.0722 * channel(0);
}

/** The CSS custom properties generated from the values above, in a stable order. */
export function cssVariables(): ReadonlyArray<readonly [string, string]> {
  const kebab = (name: string) => name.replace(/[A-Z]/g, (m) => `-${m.toLowerCase()}`);
  const entries: Array<[string, string]> = [];
  for (const [key, value] of Object.entries(colors))
    entries.push([`--ss-color-${kebab(key)}`, value]);
  for (const [name, set] of Object.entries(status)) {
    for (const [part, value] of Object.entries(set))
      entries.push([`--ss-status-${name}-${kebab(part)}`, value]);
  }
  for (const [name, set] of Object.entries(roles)) {
    for (const [part, value] of Object.entries(set))
      entries.push([`--ss-role-${name}-${kebab(part)}`, value]);
  }
  for (const [key, value] of Object.entries(radius)) entries.push([`--ss-radius-${key}`, value]);
  for (const [key, value] of Object.entries(shadow)) entries.push([`--ss-shadow-${key}`, value]);
  for (const [key, value] of Object.entries(layer)) entries.push([`--ss-layer-${key}`, value]);
  for (const [key, value] of Object.entries(space))
    entries.push([`--ss-space-${kebab(key)}`, value]);
  for (const [key, value] of Object.entries(typeScale)) {
    entries.push([`--ss-text-${key}`, value.size], [`--ss-text-${key}-line`, value.line]);
  }
  for (const [key, value] of Object.entries(controlHeight))
    entries.push([`--ss-control-${key}`, value]);
  entries.push(['--ss-font-latin', fontFamily.latin], ['--ss-font-arabic', fontFamily.arabic]);
  return entries;
}

export function renderTokensCss(): string {
  const lines = cssVariables().map(([name, value]) => `  ${name}: ${value};`);
  return `/* Generated by scripts/gen-tokens.mjs from src/tokens/tokens.ts. Do not edit by hand. */\n:root {\n${lines.join('\n')}\n}\n`;
}
