import { assetUrl } from '@/lib/site';

/** Game screenshot shown as the game window's content. */
export function GameArt({ image, className }: { image: string; className?: string }) {
  return <img src={assetUrl(image)} alt="" width={1920} height={1080} decoding="async" className={`object-cover ${className ?? ''}`} />;
}
