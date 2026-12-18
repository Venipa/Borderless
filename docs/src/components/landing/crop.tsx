import { assetUrl } from '@/lib/site';

const SOURCE = { width: 1100, height: 720 } as const;

interface CropProps {
  file: string;
  alt: string;
  /** Crop box in pixels of the 1100x720 source screenshot. */
  box: { x: number; y: number; width: number; height: number };
  className?: string;
}

/** Shows part of a screenshot without a second image file; the box keeps its aspect ratio at any width. */
export function Crop({ file, alt, box, className }: CropProps) {
  return (
    <div
      className={className}
      style={{ aspectRatio: `${box.width} / ${box.height}`, position: 'relative', overflow: 'hidden' }}
    >
      <img
        src={assetUrl(file)}
        alt={alt}
        width={SOURCE.width}
        height={SOURCE.height}
        loading="lazy"
        decoding="async"
        style={{
          position: 'absolute',
          maxWidth: 'none',
          width: `${(SOURCE.width / box.width) * 100}%`,
          left: `${(-box.x / box.width) * 100}%`,
          top: `${(-box.y / box.height) * 100}%`,
        }}
      />
    </div>
  );
}
