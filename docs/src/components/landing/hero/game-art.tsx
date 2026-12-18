import { assetUrl } from '@/lib/site';

// Made by scripts/responsive-images.ts; the stage is at most max-w-5xl (64rem) wide inside px-4.
const widths = [640, 960, 1280];
const sizes = '(min-width: 1056px) 1024px, calc(100vw - 32px)';

/** Game screenshot shown as the game window's content. */
export function GameArt({ image, className, lowPriority }: { image: string; className?: string; lowPriority?: boolean }) {
  const src = assetUrl(image);
  const srcSet = [...widths.map((w) => `${src.replace(/\.webp$/, `-${w}.webp`)} ${w}w`), `${src} 1920w`].join(', ');
  return <img src={src} srcSet={srcSet} sizes={sizes} alt="" width={1920} height={1080} decoding="async" fetchPriority={lowPriority ? 'low' : undefined} className={`object-cover ${className ?? ''}`} />;
}
