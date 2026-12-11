import { describe, expect, it } from 'vitest';
import { readPublicConfig } from './public-config';

describe('readPublicConfig', () => {
  it('falls back to /api only in development', () => {
    expect(readPublicConfig({ apiBase: undefined, mode: 'development' })).toEqual({
      apiBase: '/api',
      mode: 'development',
    });
  });

  it('refuses a production build without an API base', () => {
    expect(() => readPublicConfig({ apiBase: undefined, mode: 'production' })).toThrow(
      /no localhost fallback/,
    );
  });

  it('refuses a localhost API base in production', () => {
    expect(() =>
      readPublicConfig({ apiBase: 'http://localhost:5080/api', mode: 'production' }),
    ).toThrow(/points at localhost/);
    expect(() => readPublicConfig({ apiBase: '127.0.0.1:5080', mode: 'production' })).toThrow(
      /localhost/,
    );
  });

  it('refuses a Swagger address as the API base', () => {
    expect(() => readPublicConfig({ apiBase: '/swagger', mode: 'development' })).toThrow(/Swagger/);
  });

  it('refuses an absolute or protocol-relative API base in production', () => {
    expect(() =>
      readPublicConfig({ apiBase: 'https://example.com/api', mode: 'production' }),
    ).toThrow(/same-origin/);
    expect(() => readPublicConfig({ apiBase: '//example.com/api', mode: 'production' })).toThrow(
      /same-origin/,
    );
  });

  it('accepts a same-origin path and trims the trailing slash', () => {
    expect(readPublicConfig({ apiBase: '/api/', mode: 'production' }).apiBase).toBe('/api');
  });
});
