// Writes the resized hero screenshots and webp copies of the app screenshots into public/. Needs ImageMagick (magick) on PATH.
// Run after replacing a screenshot: bun scripts/responsive-images.ts
import { execFileSync } from 'node:child_process';

const magick = (...args: string[]) => execFileSync('magick', args, { stdio: 'inherit' });

for (const name of ['elden-ring', 'aion-2']) {
  for (const w of [640, 960, 1280]) magick(`public/${name}.webp`, '-resize', `${w}x`, '-quality', '75', `public/${name}-${w}.webp`);
}
// Lossless: same pixels as the PNGs, which stay for JSON-LD and the OG card.
for (const name of ['app-screenshot-1', 'app-screenshot-2']) {
  magick(`public/${name}.png`, '-define', 'webp:lossless=true', `public/${name}.webp`);
}
