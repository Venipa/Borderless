import { ChevronRightIcon, SearchIcon } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';

const font = '"Segoe UI Variable Text", "Segoe UI", var(--font-sans), system-ui, sans-serif';

const stores = [
  ['Steam', 7],
  ['GOG', 2],
  ['Epic', 2],
  ['Xbox', 1],
  ['EA', 1],
  ['Ubisoft', 1],
] as const;

// Same names, stores and tags as the Games screenshot in the docs.
const games = [
  { name: 'ELDEN RING™', sub: 'Steam · Today', tag: 'Own settings' },
  { name: 'Monster Hunter Wilds', sub: 'Steam · Yesterday', tag: 'Own settings' },
  { name: 'Cyberpunk 2077', sub: 'GOG · 3 days ago', tag: 'Chill' },
  { name: 'Forza Horizon 5', sub: 'Xbox · 4 days ago', tag: 'No rule' },
  { name: "Baldur's Gate 3", sub: 'Steam · 6 days ago', tag: 'Own settings' },
  { name: 'Apex Legends', sub: 'EA · 9 days ago', tag: 'No rule' },
] as const;

const initials = (name: string) =>
  name
    .split(/\s+/)
    .map((w) => w[0])
    .join('')
    .slice(0, 2)
    .toUpperCase();

/** Looping sketch of the Games page: the scan's placeholder rows, the stores it finds, then the games with their rules. */
export function GamesScan() {
  const ref = useRef<HTMLDivElement>(null);
  const [visible, setVisible] = useState(false);

  // An off-screen loop still costs frames; pause it (all parts together, so they stay in step).
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const io = new IntersectionObserver(([e]) => setVisible(e?.isIntersecting ?? false));
    io.observe(el);
    return () => io.disconnect();
  }, []);

  return (
    <div
      ref={ref}
      role="img"
      aria-label="Borderless looks through Steam, Xbox, EA, Epic, GOG and Ubisoft, then lists the installed games with when they were played and their rule."
      data-paused={visible ? undefined : ''}
      className="games-scan overflow-hidden rounded-lg border border-fd-border bg-[#202020] p-3 text-white select-none"
      style={{ fontFamily: font }}
    >
      <div aria-hidden>
        <p className="text-[15px] font-semibold leading-tight">Games</p>
        <p className="relative mt-0.5 h-4 text-[11px] text-white/70">
          <span className="gs-looking absolute inset-0">Looking for installed games…</span>
          <span className="gs-found absolute inset-0">14 games found</span>
        </p>

        <div className="mt-2.5 flex h-7 items-center gap-2 rounded-md border border-white/[0.094] bg-white/[0.061] px-2.5 text-[12px] text-white/50">
          <SearchIcon className="size-3.5 text-white/70" />
          Search games
        </div>

        <div className="mt-2 flex flex-wrap gap-1.5 text-[11px]">
          {stores.map(([store, count], i) => (
            <span
              key={store}
              className="gs-chip rounded-md border border-white/[0.084] bg-white/[0.061] px-2 py-0.5"
              style={{ animationDelay: `${200 + i * 160}ms` }}
            >
              {store} <span className="gs-count">{count}</span>
            </span>
          ))}
        </div>

        <div className="relative mt-2.5 rounded-md border border-white/[0.07] bg-white/[0.035]">
          <div className="gs-skeleton absolute inset-0 z-10">
            {games.map(({ name }) => (
              <div key={name} className="flex h-9 items-center gap-2.5 border-b border-white/[0.05] px-2.5 last:border-b-0">
                <span className="gs-bone size-6 rounded" />
                <span className="flex-1 space-y-1">
                  <span className="gs-bone block h-2 w-2/5 rounded-sm" />
                  <span className="gs-bone block h-1.5 w-1/4 rounded-sm" />
                </span>
                <span className="gs-bone h-2 w-12 rounded-sm" />
              </div>
            ))}
          </div>
          {games.map(({ name, sub, tag }, i) => (
            <div
              key={name}
              className={`gs-row relative flex h-9 items-center gap-2.5 border-b border-white/[0.05] px-2.5 last:border-b-0 ${name === 'Forza Horizon 5' ? 'gs-pick' : ''}`}
              style={{ animationDelay: `${i * 70}ms` }}
            >
              <span className="grid size-6 shrink-0 place-items-center rounded bg-white/[0.08] text-[9px] font-semibold text-white/80">
                {initials(name)}
              </span>
              <span className="min-w-0 flex-1 leading-tight">
                <span className="block truncate text-[12px]">{name}</span>
                <span className="block truncate text-[10px] text-white/60">{sub}</span>
              </span>
              <span className={`text-[11px] ${tag === 'No rule' ? 'text-white/55' : 'text-white/85'}`}>{tag}</span>
              <ChevronRightIcon className="size-3.5 text-white/50" />
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
