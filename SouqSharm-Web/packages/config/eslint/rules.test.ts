import { Linter } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, expect, it } from 'vitest';
import { importBoundary, noRawStyling, packageBoundary } from './index.js';

/**
 * The shared rules are only worth having if they fail on the thing they forbid. Each case lints a planted bad snippet
 * with the same rule options the repository uses (no type information needed for these rules).
 */
function lint(code: string, file: string, rules: Linter.RulesRecord): string[] {
  const linter = new Linter();
  const messages = linter.verify(
    code,
    [
      {
        files: ['**/*.{ts,tsx}'],
        languageOptions: {
          parser: tseslint.parser,
          parserOptions: { ecmaFeatures: { jsx: true } },
        },
        rules,
      },
    ],
    { filename: file },
  );
  return messages.map((m) => m.message);
}

const appRules = (app: string): Linter.RulesRecord => ({
  'no-restricted-imports': ['error', importBoundary(app)],
  'no-restricted-syntax': ['error', ...noRawStyling],
  'no-restricted-globals': [
    'error',
    { name: 'fetch', message: 'Call the API through @souqsharm/api-client.' },
  ],
});

describe('import boundaries', () => {
  it('rejects an app importing another app', () => {
    expect(
      lint("import x from '../../vendor/src/app/layout';", 'a.tsx', appRules('admin')).join(),
    ).toMatch(/do not import other apps/);
    expect(
      lint("import x from '../../../onboarding/app/page';", 'a.tsx', appRules('admin')).join(),
    ).toMatch(/do not import other apps/);
    expect(
      lint("import x from '../../apps/vendor/src/app/layout';", 'a.tsx', appRules('admin')).join(),
    ).toMatch(/do not import other apps/);
    expect(
      lint("import x from '@souqsharm/app-vendor';", 'a.tsx', appRules('admin')).join(),
    ).toMatch(/do not import other apps/);
  });

  it('allows an app to import its own path and the shared packages', () => {
    expect(lint("import { Button } from '@souqsharm/ui';", 'a.tsx', appRules('admin'))).toEqual([]);
    expect(lint("import { Layout } from '../../app/layout';", 'a.tsx', appRules('admin'))).toEqual(
      [],
    );
    expect(lint("import { Layout } from '../../app/layout';", 'a.tsx', appRules('vendor'))).toEqual(
      [],
    );
  });

  it('rejects reaching into a package through its src folder', () => {
    expect(
      lint(
        "import x from '@souqsharm/ui/src/components/button';",
        'a.tsx',
        appRules('admin'),
      ).join(),
    ).toMatch(/public entry point/);
  });

  it('rejects a package importing an app', () => {
    const rules: Linter.RulesRecord = { 'no-restricted-imports': ['error', packageBoundary] };
    expect(lint("import x from '../../apps/admin/src/main';", 'a.ts', rules).join()).toMatch(
      /Packages never import from apps/,
    );
  });
});

describe('styling and transport rules', () => {
  it('rejects physical-side classes, raw colours, inline styles and raw HTML', () => {
    const bad = `
      export const A = () => <div className="ml-2 text-left" style={{ color: 'red' }} />;
      export const B = '#E85109';
      export const C = () => <div dangerouslySetInnerHTML={{ __html: 'x' }} />;
    `;
    const messages = lint(bad, 'a.tsx', appRules('admin')).join('\n');
    expect(messages).toMatch(/logical Tailwind class/);
    expect(messages).toMatch(/No inline styles/);
    expect(messages).toMatch(/No raw colour/);
    expect(messages).toMatch(/safe policy/);
  });

  it('accepts logical classes', () => {
    expect(
      lint(
        'export const A = () => <div className="ms-2 ps-4 text-start start-0 rounded-s-md" />;',
        'a.tsx',
        appRules('admin'),
      ),
    ).toEqual([]);
  });

  it('rejects calling fetch directly in an app', () => {
    expect(
      lint("export const go = () => fetch('/api/x');", 'a.ts', appRules('admin')).join(),
    ).toMatch(/api-client/);
  });
});
