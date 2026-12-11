# Design tokens and brand assets

Source of truth: `packages/ui/src/tokens/tokens.ts`. `tokens.css` is generated from it (`pnpm tokens:gen`); `src/styles/styles.css` maps the CSS variables into the Tailwind theme (`bg-primary`, `text-muted`, `border-border-strong`, `bg-danger-bg`, `min-h-control`). Components use only those classes. The older teal/sand palette and fonts are not used.

## Colours

- Primary blue `#093C95`, hover `#072F76`. Accent orange `#E85109`.
- Orange on white is 3.74:1: fine for large text and UI edges, **not** for body text. So text on an accent fill is dark (`accentForeground`, 4.74:1) and accent used as text colour is the darker derived `accentText` `#B3410A` (5.71:1).
- Status colours (success, warning, danger, info) are separate from the brand colours, each with a text colour, a tint and a solid with its own foreground. Status is never colour alone: the Badge and Alert carry an icon and text.
- `borderStrong` `#778196` is for the edges of inputs and controls (3:1 on white and on the muted surface). `border` `#D0D5DD` is decorative only. The first version of `borderStrong` was `#8A94A6` and the contrast test caught it at 2.80:1 on the muted surface.

## Contrast results (WCAG 2.x, measured by `tokens.test.ts`)

| Pair                              | Colours            | Ratio   | Needed |
| --------------------------------- | ------------------ | ------- | ------ |
| text on background                | #111827 on #FFFFFF | 17.74:1 | 4.5:1  |
| text on surfaceMuted              | #111827 on #F3F5F9 | 16.25:1 | 4.5:1  |
| textMuted on background           | #4B5563 on #FFFFFF | 7.56:1  | 4.5:1  |
| textMuted on surfaceMuted         | #4B5563 on #F3F5F9 | 6.92:1  | 4.5:1  |
| primary text on background        | #093C95 on #FFFFFF | 10.04:1 | 4.5:1  |
| primary text on surfaceMuted      | #093C95 on #F3F5F9 | 9.20:1  | 4.5:1  |
| primaryForeground on primary      | #FFFFFF on #093C95 | 10.04:1 | 4.5:1  |
| primaryForeground on primaryHover | #FFFFFF on #072F76 | 12.52:1 | 4.5:1  |
| accentForeground on accent        | #111827 on #E85109 | 4.74:1  | 4.5:1  |
| accentText on background          | #B3410A on #FFFFFF | 5.71:1  | 4.5:1  |
| accent edge on background (UI)    | #E85109 on #FFFFFF | 3.74:1  | 3:1    |
| borderStrong on background (UI)   | #778196 on #FFFFFF | 3.91:1  | 3:1    |
| borderStrong on surfaceMuted (UI) | #778196 on #F3F5F9 | 3.59:1  | 3:1    |
| focusRing on background (UI)      | #093C95 on #FFFFFF | 10.04:1 | 3:1    |
| focusRing on surfaceMuted (UI)    | #093C95 on #F3F5F9 | 9.20:1  | 3:1    |
| success text on its tint          | #1B6B34 on #E6F4EA | 5.78:1  | 4.5:1  |
| success text on background        | #1B6B34 on #FFFFFF | 6.56:1  | 4.5:1  |
| success solid with onSolid        | #FFFFFF on #1B6B34 | 6.56:1  | 4.5:1  |
| warning text on its tint          | #7A4B00 on #FFF3D1 | 6.70:1  | 4.5:1  |
| warning text on background        | #7A4B00 on #FFFFFF | 7.41:1  | 4.5:1  |
| warning solid with onSolid        | #FFFFFF on #7A4B00 | 7.41:1  | 4.5:1  |
| danger text on its tint           | #B42318 on #FDECEA | 5.75:1  | 4.5:1  |
| danger text on background         | #B42318 on #FFFFFF | 6.57:1  | 4.5:1  |
| danger solid with onSolid         | #FFFFFF on #B42318 | 6.57:1  | 4.5:1  |
| info text on its tint             | #0B5C8F on #E5F1FA | 6.22:1  | 4.5:1  |
| info text on background           | #0B5C8F on #FFFFFF | 7.14:1  | 4.5:1  |
| info solid with onSolid           | #FFFFFF on #0B5C8F | 7.14:1  | 4.5:1  |

## Fonts

- Latin: Montserrat Light (300) and ExtraBold (800). Files were **not supplied**. `src/styles/fonts.css` declares them but is not imported yet; put `Montserrat-Light.woff2` and `Montserrat-ExtraBold.woff2` in `packages/ui/assets/fonts/` and import it from `styles.css`. Until then the Latin stack falls back to `"Segoe UI", system-ui, sans-serif`.
- Arabic: no UI font was supplied. Temporary stack: `"Segoe UI", Tahoma, "Noto Sans Arabic", system-ui, sans-serif`. Pending a decision.
- Fonts are never extracted from the brand-guide PDF.

## Logo and icons

Official files (`logo-horizontal.svg`, `logo-vertical.svg`, `mark.svg`, `favicon.svg` and the guide's variants) go in `packages/ui/assets/brand/`. They were not supplied, so `Wordmark` renders the text "Souq Sharm" with an accessible name. The logo is never redrawn.

## Direction and language

Arabic is RTL; English and Russian are LTR. `UiProvider` keeps `<html lang dir>` in step with the choice and stores it under `ss_lang` (the only thing the frontend persists, and it is not sensitive). Components use logical classes (`ms-`, `ps-`, `start-`, `text-start`, `border-e`); ESLint refuses `ml-`, `left-`, `text-left` and the like. Latin names, numbers and store numbers inside Arabic lines are wrapped in `<bdi>`. Russian text is about a third longer than English, so buttons and headings wrap instead of truncating.

Translations: `packages/ui/src/i18n/locales/{ar,en,ru}/common.json`. A key missing in ar or ru falls back to English; `i18n.test.ts` fails if any English key is missing in ar or ru, so a gap is visible instead of silent. The Russian and Arabic strings were written without review by a native speaker.
