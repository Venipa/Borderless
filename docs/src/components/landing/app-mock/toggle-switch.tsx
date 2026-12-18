import type { Ref } from 'react';
import { cn } from '@/lib/cn';

const ACCENT = '#cfb0dd';

/** Fluent toggle switch as drawn by the app: outline thumb when off, lilac fill and black thumb when on. */
export function ToggleSwitch({ on, ref, className }: { on: boolean; ref?: Ref<HTMLSpanElement>; className?: string }) {
  return (
    <span
      ref={ref}
      className={cn('relative inline-block h-5 w-10 shrink-0 rounded-full border transition-colors duration-[83ms] ease-out motion-reduce:transition-none', className)}
      style={{ backgroundColor: on ? ACCENT : 'transparent', borderColor: on ? ACCENT : 'rgba(255,255,255,0.545)' }}
    >
      <span
        className="absolute left-[4px] top-[3px] size-3 rounded-full transition-transform duration-[167ms] ease-[cubic-bezier(0.1,0.9,0.2,1)] motion-reduce:transition-none"
        style={{ transform: on ? 'translateX(20px)' : 'none', backgroundColor: on ? '#000' : 'rgba(255,255,255,0.786)' }}
      />
    </span>
  );
}
