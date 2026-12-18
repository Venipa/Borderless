import { useEffect, useState, type RefObject } from 'react';

/** Scale that fits a fixed design width into the element's current width; 0 until measured. */
export function useFitScale(ref: RefObject<HTMLElement | null>, designWidth: number): number {
  const [scale, setScale] = useState(0);

  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const update = () => setScale(el.clientWidth / designWidth);
    update();
    const observer = new ResizeObserver(update);
    observer.observe(el);
    return () => observer.disconnect();
  }, [ref, designWidth]);

  return scale;
}
