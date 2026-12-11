// Writes src/tokens/tokens.css from src/tokens/tokens.ts. Run: pnpm tokens:gen
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { renderTokensCss } from '../src/tokens/tokens.ts';

const target = fileURLToPath(new URL('../src/tokens/tokens.css', import.meta.url));
writeFileSync(target, renderTokensCss(), 'utf8');
process.stdout.write(`wrote ${target}\n`);
