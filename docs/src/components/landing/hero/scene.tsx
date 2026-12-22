import { MinusIcon, SquareIcon, Volume2Icon, XIcon } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { cn } from '@/lib/cn';
import { assetUrl } from '@/lib/site';
import { APP_SIZE, AppWindow } from '../app-mock';
import { dbEase, useTween } from '../app-mock/use-tween';
import { GameArt } from './game-art';
import { scenarioOrder, scenarios, type CursorTarget, type Scenario, type SceneState } from './workflow-state';

/** Design size in px; the whole scene is scaled to the stage. */
export const SCENE = { width: 1280, height: 720 } as const;
const TASKBAR = 48;
const DESKTOP = { width: SCENE.width, height: SCENE.height - TASKBAR };
const WINDOWED = { x: 40, y: 112, scale: 0.62 };
const TITLEBAR = 52; // in game-window px: about 32px once scaled
const APP = { x: 640, y: 64, width: 600, height: 600 };
// Game window while windowed, in desktop px: where the cursor lock draws its outline.
const GAME_BOX = { x: WINDOWED.x, y: WINDOWED.y - TITLEBAR * WINDOWED.scale, width: SCENE.width * WINDOWED.scale, height: (DESKTOP.height + TITLEBAR) * WINDOWED.scale };
const GAME_POINT = { x: 430, y: 330 };
const GAME_EDGE = { x: GAME_BOX.x + GAME_BOX.width - 6, y: 330 };
const TRAY = { x: 1100, y: 696 };
const CURSOR_REST = { x: 1150, y: 590 };
const EASE = 'cubic-bezier(0.1, 0.9, 0.2, 1)';

const windowGlyph = 'grid h-full w-[74px] place-items-center';

function GameTitleBar({ title, visible, rounded }: { title: string; visible: boolean; rounded: boolean }) {
  return (
    <div
      className="absolute inset-x-0 flex items-center justify-between bg-[#f3f3f3] text-[#1a1a1a] transition-[transform,opacity,border-radius] duration-500 motion-reduce:transition-none"
      style={{
        top: -TITLEBAR,
        height: TITLEBAR,
        transformOrigin: 'bottom',
        transform: visible ? 'none' : 'scaleY(0)',
        opacity: visible ? 1 : 0,
        borderRadius: rounded ? '12px 12px 0 0' : 0,
        transitionTimingFunction: EASE,
      }}
    >
      <span className="flex items-center gap-3 pl-5 text-[20px]">
        <span className="size-6 rounded-md bg-gradient-to-br from-[#c4466f] to-[#46285e]" />
        {title}
      </span>
      <span className="flex h-full">
        <span className={windowGlyph}><MinusIcon aria-hidden className="size-6" /></span>
        <span className={windowGlyph}><SquareIcon aria-hidden className="size-5" /></span>
        <span className={windowGlyph}><XIcon aria-hidden className="size-6" /></span>
      </span>
    </div>
  );
}

/** True once the page has loaded and the browser is idle. */
function useIdle() {
  const [idle, setIdle] = useState(false);

  useEffect(() => {
    const start = () => (window.requestIdleCallback ?? setTimeout)(() => setIdle(true));
    if (document.readyState === 'complete') return void start();
    window.addEventListener('load', start, { once: true });
    return () => window.removeEventListener('load', start);
  }, []);

  return idle;
}

function GameWindow({ scenario, scene }: { scenario: Scenario; scene: SceneState }) {
  const { expanded, frameless } = scene;
  const idle = useIdle();
  const transform = expanded
    ? 'translate(0px, 0px) scale(1)'
    : `translate(${WINDOWED.x}px, ${WINDOWED.y}px) scale(${WINDOWED.scale})`;

  return (
    <div
      className="absolute left-0 top-0 transition-transform duration-[600ms] motion-reduce:transition-none"
      style={{ width: DESKTOP.width, height: DESKTOP.height, transformOrigin: '0 0', transform, transitionTimingFunction: EASE }}
    >
      <div
        className="absolute inset-x-0 bottom-0 transition-[opacity,border-radius] duration-500 motion-reduce:transition-none"
        style={{
          top: -TITLEBAR,
          opacity: frameless ? 0 : 1,
          borderRadius: frameless ? 0 : 12,
          boxShadow: '0 0 0 2px rgba(0,0,0,0.5), 0 40px 80px rgba(0,0,0,0.45)',
        }}
      />
      <div
        className="absolute inset-0 overflow-hidden transition-[border-radius] duration-500 motion-reduce:transition-none"
        style={{ borderRadius: frameless ? 0 : '0 0 12px 12px' }}
      >
        {/* Later screenshots mount once the page is idle, long before their turn, and then stay mounted so switching never waits on a load. */}
        {scenarioOrder.map((id) => (id === scenarioOrder[0] || id === scenario.id || idle) && (
          <div key={id} className="absolute inset-0 transition-opacity duration-500 motion-reduce:transition-none" style={{ opacity: id === scenario.id ? 1 : 0 }}>
            <GameArt image={scenarios[id].image} className="size-full" lowPriority={id !== scenarioOrder[0]} />
          </div>
        ))}
      </div>
      <GameTitleBar title={scenario.title} visible={!frameless} rounded={!frameless} />
    </div>
  );
}

/** Windows-style volume flyout for the game: the level animates with the value. */
function VolumeFlyout({ title, visible, level, fadeMs }: { title: string; visible: boolean; level: number; fadeMs: number }) {
  const shown = useTween(level, fadeMs, dbEase);
  return (
    <div
      className="absolute z-10 flex w-[250px] items-center gap-3 rounded-lg border border-white/10 bg-[#2b2b2b]/95 px-3.5 py-3 text-white shadow-[0_8px_24px_rgba(0,0,0,0.5)] transition-opacity duration-300 motion-reduce:transition-none"
      style={{ left: GAME_BOX.x + 16, top: GAME_BOX.y + 48, opacity: visible ? 1 : 0 }}
    >
      <Volume2Icon aria-hidden className="size-5 shrink-0" />
      <span className="min-w-0 flex-1 leading-tight">
        <span className="block text-[12px] text-white/70">{title}</span>
        <span className="relative mt-2 block h-1 rounded-full bg-white/30">
          <span className="absolute inset-y-0 left-0 rounded-full bg-[#4cc2ff]" style={{ width: `${shown}%` }} />
          <span className="absolute top-1/2 size-3.5 -translate-x-1/2 -translate-y-1/2 rounded-full bg-[#4cc2ff] ring-2 ring-[#2b2b2b]" style={{ left: `${shown}%` }} />
        </span>
      </span>
      <span className="w-7 text-right text-[13px] tabular-nums">{Math.round(shown)}</span>
    </div>
  );
}

function LockOutline({ visible }: { visible: boolean }) {
  return (
    <div
      className="pointer-events-none absolute z-10 transition-opacity duration-300 motion-reduce:transition-none"
      style={{ left: GAME_BOX.x - 3, top: GAME_BOX.y - 3, width: GAME_BOX.width + 6, height: GAME_BOX.height + 6, opacity: visible ? 1 : 0 }}
    >
      <div className="size-full animate-pulse rounded-[14px] border-[3px] motion-reduce:animate-none" style={{ borderColor: '#cfb0dd', boxShadow: '0 0 24px rgba(207,176,221,0.45)' }} />
      <span className="absolute left-1/2 top-[48px] -translate-x-1/2 whitespace-nowrap rounded-full px-3.5 py-1.5 text-[14px] font-semibold text-[#1a1a1a]" style={{ backgroundColor: '#cfb0dd' }}>
        Cursor locked to window
      </span>
    </div>
  );
}

function Taskbar() {
  const icons = ['#4cc2ff', '#f7b955', '#7be07b', '#b38cf0'];
  return (
    <div
      className="absolute inset-x-0 bottom-0 bg-[#1c1c1c]/90 text-[12px] text-white/90 backdrop-blur-md"
      style={{ height: TASKBAR }}
    >
      <span className="absolute left-1/2 top-1/2 flex -translate-x-1/2 -translate-y-1/2 items-center gap-3">
        <span className="grid size-6 grid-cols-2 gap-[2px]">
          {[0, 1, 2, 3].map((i) => (
            <span key={i} className="rounded-[2px] bg-[#4cc2ff]" />
          ))}
        </span>
        {icons.map((color) => (
          <span key={color} className="size-6 rounded-md" style={{ backgroundColor: color }} />
        ))}
        <span className="size-6 rounded-md bg-gradient-to-br from-[#c4466f] to-[#46285e] ring-2 ring-white/40" />
      </span>
      <img
        src={assetUrl('/logo-128.png')}
        alt=""
        width={24}
        height={24}
        className="absolute rounded-md"
        style={{ left: TRAY.x - 12, top: TRAY.y - DESKTOP.height - 12 }}
      />
      <span className="absolute right-6 top-1/2 -translate-y-1/2 text-right leading-tight">
        8:42 PM
        <br />
        12/18/2026
      </span>
    </div>
  );
}

function Cursor({ x, y, visible, click, index }: { x: number; y: number; visible: boolean; click: boolean; index: number }) {
  return (
    <div
      className="pointer-events-none absolute left-0 top-0 z-30 transition-[transform,opacity] motion-reduce:transition-none"
      style={{
        transform: `translate(${x}px, ${y}px)`,
        opacity: visible ? 1 : 0,
        transitionDuration: '900ms, 300ms',
        transitionTimingFunction: EASE,
      }}
    >
      {click ? (
        <span
          key={index}
          className="absolute left-1 top-1 size-16 rounded-full bg-white/50 motion-reduce:hidden"
          style={{ animation: 'press-ripple 450ms ease-out both' }}
        />
      ) : null}
      <svg
        width="32"
        height="32"
        viewBox="0 0 24 24"
        className={cn('relative drop-shadow-[0_2px_3px_rgba(0,0,0,0.5)] transition-transform duration-100 motion-reduce:transition-none', click && 'scale-90')}
        style={{ transformOrigin: '3px 2px' }}
      >
        <path d="M4 2v17l4.5-4.2 3 6.7 2.6-1.2-3-6.6H18z" fill="#000" stroke="#fff" strokeWidth="1.4" strokeLinejoin="round" />
      </svg>
    </div>
  );
}

/** Desktop with the game window, the app window and a cursor, all positioned in design pixels. */
export function Scene({ scenario, scene, scale, index }: { scenario: Scenario; scene: SceneState; scale: number; index: number }) {
  const root = useRef<HTMLDivElement>(null);
  const borderlessToggle = useRef<HTMLSpanElement>(null);
  const expandToggle = useRef<HTMLSpanElement>(null);
  const lockToggle = useRef<HTMLSpanElement>(null);
  const customSegment = useRef<HTMLSpanElement>(null);
  const track = useRef<HTMLSpanElement>(null);
  const field = useRef<HTMLDivElement>(null);
  const pick = useRef<HTMLDivElement>(null);
  const cover = useRef<HTMLDivElement>(null);
  const [cursor, setCursor] = useState(CURSOR_REST);

  useEffect(() => {
    const rootRect = root.current?.getBoundingClientRect();
    const key: CursorTarget = scene.cursor;
    if (key === 'rest') return setCursor(CURSOR_REST);
    if (key === 'game') return setCursor(GAME_POINT);
    if (key === 'edge') return setCursor(GAME_EDGE);
    if (!rootRect || scale === 0) return;
    const targets = { borderless: borderlessToggle, expand: expandToggle, lock: lockToggle, custom: customSegment, cover, field, pick } as const;
    if (key === 'thumbFrom' || key === 'thumbTo') {
      const rect = track.current?.getBoundingClientRect();
      if (!rect) return;
      const value = key === 'thumbFrom' ? 30 : 10;
      return setCursor({ x: (rect.left + (rect.width * value) / 100 - rootRect.left) / scale, y: (rect.top + rect.height / 2 - rootRect.top) / scale });
    }
    const rect = key in targets ? targets[key as keyof typeof targets].current?.getBoundingClientRect() : null;
    if (!rect) return;
    setCursor({
      x: (rect.left + rect.width * 0.55 - rootRect.left) / scale,
      y: (rect.top + rect.height * 0.5 - rootRect.top) / scale,
    });
  }, [scene.cursor, scale, scenario.id]);

  return (
    <div
      ref={root}
      className="absolute left-0 top-0 overflow-hidden transition-opacity duration-300 motion-reduce:transition-none"
      style={{ width: SCENE.width, height: SCENE.height, transformOrigin: '0 0', transform: `scale(${scale})`, opacity: scale === 0 ? 0 : 1 }}
    >
      <div
        className="absolute inset-0"
        style={{
          background:
            'radial-gradient(60% 80% at 20% 30%, #3b7fd8 0%, transparent 60%), radial-gradient(50% 70% at 85% 80%, #7a4ad6 0%, transparent 60%), linear-gradient(135deg, #0f2a5a, #1b4a9a 60%, #0d1f48)',
        }}
      />
      <GameWindow scenario={scenario} scene={scene} />
      <VolumeFlyout title={scenario.title} visible={scene.flyout.visible} level={scene.flyout.level} fadeMs={scene.flyout.fadeMs} />
      <LockOutline visible={scene.lockOutline} />
      <Taskbar />

      <div
        className="absolute z-20 overflow-hidden rounded-[10px] border border-white/10 shadow-[0_24px_60px_rgba(0,0,0,0.55)] transition-[transform,opacity] duration-500 motion-reduce:transition-none"
        style={{
          left: APP.x,
          top: APP.y,
          width: APP.width,
          height: APP.height,
          transformOrigin: `${TRAY.x - APP.x}px ${TRAY.y - APP.y}px`,
          transform: scene.minimized ? 'scale(0.04)' : 'none',
          opacity: scene.minimized ? 0 : 1,
          transitionTimingFunction: EASE,
        }}
      >
        <div style={{ transformOrigin: '0 0', transform: `scale(${APP.width / APP_SIZE})` }}>
          <AppWindow
            page={scene.page}
            gamesLoaded={scene.gamesLoaded}
            coverHover={scene.coverHover}
            coverPressed={scene.coverPressed}
            coverRef={cover}
            game={scenario}
            lockCursor={scene.lockOn}
            audio={scene.audio}
            volume={scene.volume}
            frontVolume={scene.frontVolume}
            frontLive={scene.frontLive}
            lockRef={lockToggle}
            customRef={customSegment}
            trackRef={track}
            borderless={scene.borderlessOn}
            expand={scene.expandOn}
            query={scene.query}
            pickerOpen={scene.pickerOpen}
            picked={scene.picked}
            borderlessRef={borderlessToggle}
            expandRef={expandToggle}
            fieldRef={field}
            pickRef={pick}
          />
        </div>
      </div>

      <Cursor x={cursor.x} y={cursor.y} visible={scene.cursor !== 'hidden'} click={scene.click} index={index} />
    </div>
  );
}
