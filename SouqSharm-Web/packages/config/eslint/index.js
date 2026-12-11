// Shared flat ESLint config. One rule set for every app and package.
import js from '@eslint/js';
import globals from 'globals';
import prettier from 'eslint-config-prettier';
import reactHooks from 'eslint-plugin-react-hooks';
import tseslint from 'typescript-eslint';

// Tailwind classes that point at a physical side. Components use logical ones (ms-, ps-, start-, text-start)
// so Arabic (RTL) and English/Russian (LTR) share one markup.
const PHYSICAL_SIDE =
  '(^|\\s)(-?)(ml|mr|pl|pr|left|right|rounded-l|rounded-r|border-l|border-r|text-left|text-right)(-|\\s|$)';

const APPS = ['admin', 'vendor', 'onboarding'];

export const importBoundary = (own) => ({
  patterns: [
    {
      // Another app, reached by its package name, by apps/<name>, or by a relative path that climbs into <name>/src or <name>/app.
      group: APPS.filter((app) => app !== own).flatMap((app) => [
        `@souqsharm/app-${app}`,
        `**/apps/${app}`,
        `**/apps/${app}/**`,
        `**/${app}/src/**`,
        `**/${app}/app/**`,
      ]),
      message: 'Apps do not import other apps. Move shared code to a package under packages/.',
    },
    {
      group: ['@souqsharm/*/src/*', '@souqsharm/*/src/**'],
      message: 'Import a package through its public entry point, not through its src folder.',
    },
  ],
});

export const packageBoundary = {
  patterns: [
    {
      group: ['**/apps/*', '**/apps/*/**'],
      message: 'Packages never import from apps.',
    },
    {
      group: ['@souqsharm/*/src/*', '@souqsharm/*/src/**'],
      message: 'Import a package through its public entry point, not through its src folder.',
    },
  ],
};

export const noRawStyling = [
  {
    selector: `Literal[value=/${PHYSICAL_SIDE}/]`,
    message:
      'Use a logical Tailwind class (ms-, me-, ps-, pe-, start-, end-, text-start, text-end) so RTL and LTR share one layout.',
  },
  {
    selector: 'JSXAttribute[name.name="style"]',
    message: 'No inline styles. Use a token-backed Tailwind class.',
  },
  {
    selector: 'Literal[value=/^#[0-9a-fA-F]{3,8}$/]',
    message: 'No raw colour. Use a token from packages/ui.',
  },
  {
    selector: 'JSXAttribute[name.name="dangerouslySetInnerHTML"]',
    message: 'Untrusted HTML needs an explicit safe policy. None exists yet.',
  },
];

export const baseConfig = tseslint.config(
  { ignores: ['**/dist/**', '**/.next/**', '**/coverage/**', '**/node_modules/**', '**/*.d.ts'] },
  js.configs.recommended,
  ...tseslint.configs.recommendedTypeChecked,
  {
    languageOptions: {
      globals: { ...globals.browser, ...globals.node },
      parserOptions: { projectService: true },
    },
    rules: {
      'no-console': 'error',
      '@typescript-eslint/no-explicit-any': 'error',
      '@typescript-eslint/consistent-type-imports': 'error',
      '@typescript-eslint/no-floating-promises': 'error',
      '@typescript-eslint/no-misused-promises': 'error',
    },
  },
  {
    files: ['**/*.{ts,tsx}'],
    plugins: { 'react-hooks': reactHooks },
    rules: {
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'error',
    },
  },
  // Apps: no other app, no raw fetch (the transport owns CSRF and refresh), no raw styling.
  ...['admin', 'vendor', 'onboarding'].map((app) => ({
    files: [`apps/${app}/src/**/*.{ts,tsx}`, `apps/${app}/app/**/*.{ts,tsx}`],
    rules: {
      'no-restricted-imports': ['error', importBoundary(app)],
      'no-restricted-globals': [
        'error',
        { name: 'fetch', message: 'Call the API through @souqsharm/api-client.' },
      ],
      'no-restricted-syntax': ['error', ...noRawStyling],
    },
  })),
  // Packages: no apps. Only api-client may call fetch.
  {
    files: ['packages/*/src/**/*.{ts,tsx}'],
    rules: {
      'no-restricted-imports': ['error', packageBoundary],
      'no-restricted-syntax': ['error', ...noRawStyling],
    },
  },
  {
    files: [
      'packages/ui/src/**/*.{ts,tsx}',
      'packages/auth/src/**/*.{ts,tsx}',
      'packages/notifications/src/**/*.{ts,tsx}',
    ],
    rules: {
      'no-restricted-globals': [
        'error',
        { name: 'fetch', message: 'Call the API through @souqsharm/api-client.' },
      ],
    },
  },
  // Token definitions are where raw colours are allowed to live.
  {
    files: [
      'packages/ui/src/tokens/**/*.{ts,js,mjs}',
      'packages/ui/scripts/**/*.mjs',
      '**/*.test.{ts,tsx}',
    ],
    rules: { 'no-restricted-syntax': 'off' },
  },
  {
    files: ['**/*.{js,mjs,cjs}'],
    ...tseslint.configs.disableTypeChecked,
  },
  prettier,
);

export default baseConfig;
