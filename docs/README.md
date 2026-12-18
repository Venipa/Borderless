# Borderless Docs

Docs and landing page for [Borderless](https://github.com/Venipa/Borderless), built with
[TanStack Start](https://tanstack.com/start) and [Fumadocs](https://fumadocs.dev). The build prerenders
every route to static files for GitHub Pages at https://venipa.github.io/Borderless/.

## Commands

```bash
cd docs
bun install
bun run dev          # http://localhost:3000/Borderless/
bun run build        # static site in dist/client
bun run serve        # serve dist/client under /Borderless/ on http://localhost:4173/Borderless/
bun run types:check
```

## How it is built

- `SITE_URL` sets the public URL and base path (default `https://venipa.github.io/Borderless`). It drives
  the Vite `base`, canonical URLs, OG tags, sitemap and `llms.txt` links.
- The latest GitHub release (version, assets, notes) is read at build time. The workflow also runs nightly,
  so the download section stays current. If the API fails, the page falls back to a link to the releases page.
  Set `GITHUB_TOKEN` to authenticate the request.
- OG images (`/og/home.png`, `/og/docs/<page>/image.png`) are rendered with Takumi during `build` into
  `public/og` (git-ignored).
- Docs content lives in `content/docs`. Search (`/api/search`), `llms.txt`, `llms-full.txt` and per-page
  `.md` files are generated from it.

Deployed by `.github/workflows/docs.yml`.
