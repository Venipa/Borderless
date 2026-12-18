import { useEffect, useRef, useState } from 'react';

/** Maps linear time 0-1 to progress 0-1; gets the start and end values for curves that depend on them. */
export type Ease = (t: number, from: number, to: number) => number;

const easeOutQuart: Ease = (t) => 1 - (1 - t) ** 4;

/** Equal decibel steps like the app's volume fade: level(t) = from * (to / from) ** t, normalised to progress. */
export const dbEase: Ease = (t, from, to) => {
  const a = Math.max(from, 1);
  const b = Math.max(to, 1);
  return a === b ? 1 : (a * (b / a) ** t - a) / (b - a);
};

/** Eases a number toward its target with rAF (CSS can't animate text); jumps under reduced motion. */
export function useTween(target: number, ms: number, ease: Ease = easeOutQuart): number {
  const [value, setValue] = useState(target);
  const current = useRef(target);

  useEffect(() => {
    const from = current.current;
    if (from === target) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      current.current = target;
      setValue(target);
      return;
    }
    const t0 = performance.now();
    let raf = 0;
    const step = (now: number) => {
      const t = Math.min(1, (now - t0) / ms);
      current.current = from + (target - from) * ease(t, from, target);
      setValue(current.current);
      if (t < 1) raf = requestAnimationFrame(step);
    };
    raf = requestAnimationFrame(step);
    return () => cancelAnimationFrame(raf);
  }, [target, ms, ease]);

  return value;
}
