import type { CSSProperties, Ref } from 'react';
import { GameArt } from '../hero/game-art';
import { FluentIcon } from './fluent-icons';
import { c, Combo, control, display, selected, textBox, weight } from './theme';

export interface GamesPageProps {
  /** False shows the skeleton the app draws while it scans for games. */
  gamesLoaded: boolean;
  /** Hover and press of the first cover (ELDEN RING™), the one the cursor opens. */
  coverHover: boolean;
  coverPressed: boolean;
  coverRef: Ref<HTMLDivElement>;
}

type Tag = 'Own settings' | 'Chill' | 'No rule';

/** Found games in the order of the app's capture; art only where the hero has a screenshot. */
const games: { name: string; tag: Tag; art?: string }[] = [
  { name: 'ELDEN RING™', tag: 'No rule', art: '/elden-ring.webp' },
  { name: 'Monster Hunter Wilds', tag: 'Own settings' },
  { name: 'Cyberpunk 2077', tag: 'Chill' },
  { name: 'Forza Horizon 5', tag: 'No rule' },
  { name: "Baldur's Gate 3", tag: 'Own settings' },
  { name: 'AION2', tag: 'No rule', art: '/aion-2.webp' },
  { name: 'Apex Legends', tag: 'No rule' },
  { name: 'Path of Exile 2', tag: 'Own settings' },
  { name: 'Alan Wake 2', tag: 'No rule' },
  { name: 'Hollow Knight', tag: 'Own settings' },
  { name: "Assassin's Creed Shadows", tag: 'No rule' },
  { name: 'Hades II', tag: 'Own settings' },
  { name: 'Stardew Valley', tag: 'No rule' },
  { name: 'Diablo IV', tag: 'Chill' },
];

const stores = [['All', 14], ['Steam', 7], ['GOG', 2], ['Epic', 2], ['Xbox', 1], ['EA', 1], ['Ubisoft', 1]] as const;

/** First letters of the first two words, like the app's cover fallback. */
const initials = (name: string) =>
  name
    .split(/\s+/)
    .slice(0, 2)
    .map((word) => word[0])
    .join('')
    .toUpperCase();

const coverBox = 'relative w-full overflow-hidden rounded-lg pt-[150%]';

/** Shimmer over a placeholder (the app's .sk), reusing the landing's sweep keyframes. */
const Sweep = () => (
  <span
    aria-hidden
    className="absolute inset-0 motion-reduce:hidden"
    style={{ background: `linear-gradient(100deg, transparent 20%, ${c.sweep} 50%, transparent 80%)`, animation: 'gs-sweep 1400ms linear infinite' }}
  />
);

const Bone = ({ className, style }: { className: string; style?: CSSProperties }) => (
  <span className={`relative block overflow-hidden rounded-md ${className}`} style={{ backgroundColor: c.tile, ...style }}>
    <Sweep />
  </span>
);

function SkeletonTile() {
  return (
    <div className="flex flex-col">
      <Bone className={`${coverBox} rounded-lg`} />
      <Bone className="mt-2 h-2.5 w-4/5" />
      <Bone className="mt-1.5 h-2.5 w-[45%]" />
    </div>
  );
}

function GameTile({ name, tag, art, hover, pressed, coverRef }: (typeof games)[number] & { hover?: boolean; pressed?: boolean; coverRef?: Ref<HTMLDivElement> }) {
  return (
    <div className="flex min-w-0 flex-col">
      <div
        ref={coverRef}
        className={`${coverBox} border transition-[transform,border-color] duration-[120ms] ease-out motion-reduce:transition-none`}
        style={{ backgroundColor: c.tile, borderColor: hover ? c.accent : c.rowLine, transform: hover && !pressed ? 'translateY(-2px)' : 'none' }}
      >
        {art ? (
          <GameArt image={art} lowPriority={art !== games[0]?.art} className="absolute inset-0 size-full" />
        ) : (
          <span className="absolute inset-0 grid place-items-center text-[28px]" style={{ fontFamily: display, fontWeight: weight.title, color: c.muted }}>
            {initials(name)}
          </span>
        )}
      </div>
      <span className="mt-1.5 truncate text-[13px] leading-5">{name}</span>
      <span className="text-[13px] leading-5" style={{ color: c.muted }}>{tag}</span>
    </div>
  );
}

/** The app's Games page in covers view: search, sort, store chips, then a grid of covers (a skeleton until the scan ends). */
export function GamesPage({ gamesLoaded, coverHover, coverPressed, coverRef }: GamesPageProps) {
  return (
    <div className="flex h-full flex-col pt-4">
      <h2 className="mx-6 text-[20px] leading-7" style={{ fontFamily: display, fontWeight: weight.title }}>Games</h2>
      <p className="mx-6 mt-1 text-[12px] leading-4 tracking-[0.015em]" style={{ color: c.muted }}>
        Installed games Borderless found. Click one to open or create its rule.
      </p>

      <div className="mx-6 mt-3 flex gap-2">
        <span className="flex h-[34px] flex-1 items-center gap-3 rounded-md pl-[11px]" style={textBox}>
          <FluentIcon name="search" style={{ color: c.muted }} />
          <span style={{ color: c.placeholder }}>Search games</span>
        </span>
        <Combo value="Last played" width={160} height={34} />
      </div>

      <div className="mx-6 mb-1 mt-2.5 flex items-center gap-1.5">
        {stores.map(([store, count], i) => (
          <span key={store} className="flex h-[30px] items-center rounded-md px-[13px] pb-0.5 text-[13px]" style={i === 0 ? selected : control}>
            {`${store} ${count}`}
          </span>
        ))}
        <span className="flex-1" />
        {(['grid', 'listView'] as const).map((icon, i) => (
          <span key={icon} className="grid h-[30px] w-[34px] place-items-center rounded-md" style={i === 0 ? selected : control}>
            <FluentIcon name={icon} size={14} />
          </span>
        ))}
      </div>

      <div className="grid grid-cols-5 gap-x-3 gap-y-4 px-6 pt-3">
        {gamesLoaded
          ? games.map((game, i) => <GameTile key={game.name} {...game} {...(i === 0 ? { hover: coverHover, pressed: coverPressed, coverRef } : {})} />)
          : games.slice(0, 12).map((game) => <SkeletonTile key={game.name} />)}
      </div>
    </div>
  );
}
