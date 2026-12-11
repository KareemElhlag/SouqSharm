# Shared UI: reference colours and components

Source of truth stays `packages/ui/src/tokens/tokens.ts`. Run `pnpm --filter @souqsharm/ui tokens:gen` after any change; `tokens.test.ts` fails when the generated css is out of date or a pair misses its contrast ratio.

## Colours: brand plus the storefront reference

The brand guide gives blue `#093C95` (primary) and orange `#E85109` (accent). Karim asked for more colours, read from the storefront reference image (pixel samples, not the brand guide). They sit beside the brand colours and never replace them.

| Role              | Colour               | Used for                                                                                               |
| ----------------- | -------------------- | ------------------------------------------------------------------------------------------------------ |
| highlight         | `#FDBE2C`            | call to action on dark navy and photos; text on it is `#111827` (10.63:1) because white is only 1.67:1 |
| navyDeep, navyMid | `#012A50`, `#276DAC` | footer and trust bar; white on them is 14.50:1 and 5.43:1; highlight on navyDeep is 8.68:1             |
| offer             | swatch `#F5243E`     | sale and offer badges, offer button                                                                    |
| fresh             | swatch `#3CA948`     | "New" badges                                                                                           |
| career            | swatch `#53206F`     | job and career areas                                                                                   |
| sky               | swatch `#0290EB`     | shop and information accents                                                                           |

Each of offer, fresh, career and sky has four values: `swatch` (the sampled colour: large shapes, icons and edges only, never small text), `solid` with `onSolid` (a filled button or badge, at least 4.5:1), `tint` (a quiet background) and `text` (text on white or on the tint, at least 4.5:1). The sampled red, green and sky blue fail as text or under white text, so their `solid` and `text` values are darker derived colours, listed in the contrast test.

Tailwind classes: `bg-highlight text-on-highlight`, `bg-navy-deep text-on-navy`, `bg-offer-solid text-offer-on-solid`, `bg-offer-tint text-offer-text`, and the same for `fresh`, `career`, `sky`.

## Layout tokens

`shadow-card`, `shadow-raised`, `shadow-overlay`; layers `--ss-layer-raised` (40, menus), `--ss-layer-overlay` (50, dialogs), `--ss-layer-floating` (60, tooltips); `p-card` and `p-card-wide` (1 and 1.5 rem inner spacing); `text-heading`, `text-title`, `text-display`, `text-caption`; radius `xl`. The breakpoints object records 640, 768, 1024 and 1280; 768 is where controls change from the 44 px touch size to the compact size.

## Components (`@souqsharm/ui`)

Card (Header, Title, Description, Content, Footer), Table (Caption, Header, Body, Row, Head, Cell), Pagination, Breadcrumb, Tabs, Select, DropdownMenu, Tooltip, Dialog, Label, Field, Textarea, Checkbox, Separator and EmptyState, next to Button, Input, Badge, Alert, Skeleton and DataState. Button gains the `highlight` and `offer` variants; Badge gains the `offer`, `fresh`, `career`, `sky` and `highlight` tones.

Rules every component follows: colours come from tokens only (a test rejects raw hex in components); logical utilities only, so Arabic RTL works, and direction arrows use `rtl:rotate-180`; a component owns no message text, so Pagination takes `labels`, Dialog takes `closeLabel` and a `title`, Field takes the label, hint and error from the caller; status and offers are never colour alone; a tooltip never carries the only copy of information.

Select is a styled native `select` (accessible, uses the phone's own picker, needs no RTL code). Tabs, DropdownMenu, Tooltip, Label, Checkbox and Dialog use Radix, pinned exactly in the workspace catalog.

## Adding a component with shadcn

`packages/ui/components.json` points the shadcn CLI and the shadcn MCP server at `packages/ui/src` (aliases `@/components`, `@/lib/cn`). After the CLI writes a file: replace its `@/` imports with relative imports, replace any colour class that is not a token class, check it works in RTL, export it from `src/index.ts`, add a test and a line in `preview/components-gallery.tsx`. Open the gallery with `pnpm --filter @souqsharm/ui preview` and `/?view=components&lang=ar`.

## Not done

Storefront components (product card, category tile, promo banner, header and footer of the shop) wait for the first storefront screen. Arabic and Russian sample texts are not native reviewed. Axe and 200 percent text size were not run.
