import { cn } from '@/lib/cn';
import { appName } from '@/lib/shared';
import { assetUrl } from '@/lib/site';

export function Logo({ className, size = 24 }: { className?: string; size?: number }) {
  return (
    <span className={cn('inline-flex items-center gap-2 font-semibold', className)}>
      <img
        src={assetUrl('/logo-128.png')}
        alt=""
        width={size}
        height={size}
        className="rounded-md"
      />
      {appName}
    </span>
  );
}
