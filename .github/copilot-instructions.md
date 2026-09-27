- @azure Rule - Use Azure Tools - When handling requests related to Azure, always use your tools.
- @azure Rule - Use Azure Best Practices - When handling requests related to Azure, always invoke your `azmcp_bestpractices_get` tool first.
- @azure Rule - Enable Best Practices - If you do not have an `azmcp_bestpractices_get` tool ask the user to enable it.

## Responsive UI rules for all contributors and coding agents

- Every new or modified Razor View must work on phones, tablets, and desktop. Preserve desktop behavior when fixing mobile layouts.
- Reuse the installed Bootstrap version, shared layout, semantic theme tokens, and existing components. Prefer `container`, `row`, and responsive `col-*` grids; do not add another UI framework.
- Use mobile-first layouts and logical CSS properties so Arabic RTL and English LTR both work. Keep both light and dark themes readable.
- Avoid fixed widths and unnecessary fixed heights. Grid/flex children must shrink (`min-width: 0`); long values must wrap or have an accessible truncation strategy.
- Photos must scale within their container and keep aspect ratio. Detail images need bounded size and `object-fit: contain`. Do not apply global image sizing to map tiles or camera canvases.
- Wrap every records table in a keyboard-focusable `.table-responsive` region with a descriptive accessible label. Scrolling belongs inside the table region, not on the whole page.
- Forms, cards, dialogs, action groups, map panels, and camera controls must fit narrow screens. Keep labels visible and touch targets approximately 44px. Allow action rows to wrap.
- Reuse `theme.css` and `responsive.css` before creating page-specific styles. Keep behavior in external scripts and views reasonably small.
- Verify representative changes at 390px, 768px, and 1440px, in Arabic/English and light/dark where relevant. Check overflow, keyboard focus, image proportions, long content, and mobile navigation. Camera layouts also need short/landscape viewport checks.
- Run the relevant existing regression/browser checks. Do not remove assertions to conceal failures. Clearly distinguish automated simulated-camera checks from real-device testing.
