import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { brand, contrastPairs, contrastRatio, renderTokensCss, status } from './tokens';

describe('design tokens', () => {
  it('uses the brand guide colours', () => {
    expect(brand.primary).toBe('#093C95');
    expect(brand.accent).toBe('#E85109');
  });

  it.each(contrastPairs.map((pair) => [pair.name, pair] as const))(
    '%s reaches its WCAG AA ratio',
    (_name, pair) => {
      const ratio = contrastRatio(pair.fg, pair.bg);
      expect(
        ratio,
        `${pair.fg} on ${pair.bg} is ${ratio.toFixed(2)}:1, needs ${pair.min}:1`,
      ).toBeGreaterThanOrEqual(pair.min);
    },
  );

  it('does not use the accent as small text on white (it is below 4.5:1 there)', () => {
    expect(contrastRatio(brand.accent, '#FFFFFF')).toBeLessThan(4.5);
  });

  it('keeps status colours separate from brand colours', () => {
    const brandValues = new Set<string>(Object.values(brand));
    for (const set of Object.values(status)) {
      for (const value of Object.values(set)) {
        expect(brandValues.has(value)).toBe(false);
      }
    }
  });

  it('has a generated tokens.css that matches tokens.ts (run `pnpm tokens:gen` after changing tokens.ts)', () => {
    const onDisk = readFileSync(join(import.meta.dirname, 'tokens.css'), 'utf8');
    expect(onDisk).toBe(renderTokensCss());
  });
});

describe('reference colours and layout tokens', () => {
  it('keeps the brand colours as the primary and accent and adds the reference colours beside them', async () => {
    const { colors, roles } = await import('./tokens');
    expect(colors.primary).toBe('#093C95');
    expect(colors.accent).toBe('#E85109');
    expect(colors.highlight).toBe('#FDBE2C');
    expect(Object.keys(roles)).toEqual(['offer', 'fresh', 'career', 'sky']);
  });

  it('puts every role and layout value into the generated css', () => {
    const css = renderTokensCss();
    for (const name of [
      '--ss-role-offer-solid',
      '--ss-role-sky-text',
      '--ss-color-navy-deep',
      '--ss-shadow-overlay',
      '--ss-layer-floating',
      '--ss-space-card-wide',
      '--ss-text-title-line',
    ]) {
      expect(css).toContain(name);
    }
  });

  it('switches to the compact controls at 768, as the components assume', async () => {
    const { breakpoints } = await import('./tokens');
    expect(breakpoints.md).toBe(768);
  });

  it('has no raw hex colour in a component (colours come from tokens)', async () => {
    const { readdirSync } = await import('node:fs');
    const dir = join(import.meta.dirname, '..', 'components');
    for (const file of readdirSync(dir).filter(
      (name) => name.endsWith('.tsx') && !name.includes('.test.'),
    )) {
      expect(readFileSync(join(dir, file), 'utf8'), file).not.toMatch(/#[0-9a-fA-F]{6}\b/);
    }
  });
});
