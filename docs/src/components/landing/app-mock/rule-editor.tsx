import { AppWindowIcon, ChevronRightIcon, InfoIcon, MenuIcon, SearchIcon, MinusIcon, SettingsIcon, SlidersHorizontalIcon, SquareIcon, Trash2Icon, Volume2Icon, XIcon, MonitorCogIcon } from 'lucide-react';
import type { ReactNode, Ref } from 'react';
import { appName } from '@/lib/shared';
import { assetUrl } from '@/lib/site';
import { ToggleSwitch } from './toggle-switch';
import { useTween } from './use-tween';

const ACCENT = '#cfb0dd';
const font = '"Segoe UI Variable Text", "Segoe UI", var(--font-sans), system-ui, sans-serif';
const display = '"Segoe UI Variable Display", "Segoe UI", var(--font-sans), system-ui, sans-serif';

export type AudioMode = 'off' | 'mute' | 'custom';

export interface RuleEditorProps {
  /** The picked game's executable and window title. */
  game: { exe: string; title: string };
  borderless: boolean;
  expand: boolean;
  lockCursor: boolean;
  audio: AudioMode;
  /** Background volume in percent (0-100), shown while audio is custom. */
  volume: number;
  /** Typed into the executable search field while the picker is open. */
  query: string;
  pickerOpen: boolean;
  picked: boolean;
  borderlessRef: Ref<HTMLSpanElement>;
  expandRef: Ref<HTMLSpanElement>;
  fieldRef: Ref<HTMLDivElement>;
  pickRef: Ref<HTMLDivElement>;
  lockRef: Ref<HTMLSpanElement>;
  customRef: Ref<HTMLSpanElement>;
  /** Slider track; the cursor aims at the thumb along it. */
  trackRef: Ref<HTMLSpanElement>;
}

const processes = [
  { exe: 'chrome.exe', title: 'New Tab - Google Chrome' },
  { exe: 'Discord.exe', title: '#general - Discord' },
  { exe: 'eldenring.exe', title: 'ELDEN RING™' },
  { exe: 'Aion2.exe', title: 'AION2' }, // mock name
  { exe: 'steam.exe', title: 'Steam' },
  { exe: 'Spotify.exe', title: 'Spotify Premium' },
] as const;

/** Every case-insensitive match in accent, like the app's process picker. */
function Marked({ text, query }: { text: string; query: string }) {
  if (!query) return <>{text}</>;
  const parts = text.split(new RegExp(`(${query})`, 'gi'));
  return (
    <>
      {parts.map((part, i) =>
        part.toLowerCase() === query.toLowerCase() ? (
          <span key={i} className="font-semibold" style={{ color: ACCENT }}>
            {part}
          </span>
        ) : (
          part
        ),
      )}
    </>
  );
}

function ProcessField({ game, query, pickerOpen, picked, fieldRef, pickRef }: Pick<RuleEditorProps, 'game' | 'query' | 'pickerOpen' | 'picked' | 'fieldRef' | 'pickRef'>) {
  const matches = processes.filter(({ exe, title }) => `${exe} ${title}`.toLowerCase().includes(query.toLowerCase()));
  const active = matches.findIndex(({ exe }) => exe === game.exe);
  return (
    <div className="relative z-10">
      <div
        ref={fieldRef}
        className="flex h-8 items-center gap-2 rounded-md border border-white/[0.094] bg-white/[0.061] px-2.5 text-[13px]"
        style={{ borderBottomColor: pickerOpen ? ACCENT : 'rgba(255,255,255,0.545)', borderBottomWidth: pickerOpen ? 2 : 1 }}
      >
        <SearchIcon aria-hidden className="size-3.5 text-white/70" />
        {picked ? game.exe : query ? query : <span className="text-white/50">Search running processes</span>}
        {pickerOpen ? <span className="-ml-1.5 h-4 w-px animate-pulse bg-white" /> : null}
      </div>
      {pickerOpen ? (
        <div className="absolute inset-x-0 top-[calc(100%+4px)] rounded-lg border border-white/[0.084] bg-[#2c2c2c] py-1 shadow-[0_8px_24px_rgba(0,0,0,0.45)]">
          {matches.map(({ exe, title }, i) => (
            <div
              key={exe}
              ref={exe === game.exe ? pickRef : undefined}
              className={`relative mx-1 flex items-center gap-2.5 rounded-md px-2.5 py-1.5 ${i === active ? 'bg-white/[0.061]' : ''}`}
            >
              {i === active ? <span className="absolute left-0 h-4 w-[3px] rounded-sm" style={{ backgroundColor: ACCENT }} /> : null}
              <AppWindowIcon aria-hidden className="size-4 shrink-0 text-white/60" />
              <span className="min-w-0 leading-tight">
                <span className="block text-[13px]"><Marked text={exe} query={query} /></span>
                <span className="block truncate text-[11px] text-white/60"><Marked text={title} query={query} /></span>
              </span>
            </div>
          ))}
        </div>
      ) : null}
    </div>
  );
}

function Row({ label, info, children }: { label: string; info?: boolean; children: ReactNode }) {
  return (
    <div className="flex h-[34px] items-center justify-between">
      <span className="text-[13px]">{label}</span>
      <span className="flex items-center gap-2.5">
        {info ? <InfoIcon aria-hidden className="size-3.5 text-white/60" /> : null}
        {children}
      </span>
    </div>
  );
}

const Card = ({ children, className = '' }: { children: ReactNode; className?: string }) => (
  <div className={`rounded-lg border border-white/[0.084] bg-white/[0.051] px-3.5 ${className}`}>{children}</div>
);

const Heading = ({ children }: { children: ReactNode }) => (
  <h3 className="mb-1.5 mt-3.5 text-[13px] font-semibold" style={{ fontFamily: display }}>{children}</h3>
);

function Segmented({ value, customRef }: { value: AudioMode; customRef: Ref<HTMLSpanElement> }) {
  const options: [AudioMode, string][] = [['off', 'Off'], ['mute', 'Mute'], ['custom', 'Custom']];
  return (
    <span className="flex overflow-hidden rounded border border-white/[0.094] text-[12px]">
      {options.map(([mode, name]) => (
        <span
          key={mode}
          ref={mode === 'custom' ? customRef : undefined}
          className="px-3 py-1 transition-colors duration-150 first:border-0 motion-reduce:transition-none [&:not(:first-child)]:border-l [&:not(:first-child)]:border-white/[0.094]"
          style={mode === value ? { backgroundColor: ACCENT, color: '#1a1a1a' } : { backgroundColor: 'rgba(255,255,255,0.061)' }}
        >
          {name}
        </span>
      ))}
    </span>
  );
}

/** Mounted only while custom, so it starts at the current value instead of easing in from an old scene. */
function Volume({ value, trackRef }: { value: number; trackRef: Ref<HTMLSpanElement> }) {
  const shown = useTween(value, 900);
  return (
    <div className="mt-3 flex items-center gap-2.5">
      <Volume2Icon aria-hidden className="size-3.5 text-white/60" />
      <span ref={trackRef} className="relative h-1 flex-1 rounded-full" style={{ backgroundColor: 'rgba(255,255,255,0.36)' }}>
        <span className="absolute inset-y-0 left-0 rounded-full" style={{ width: `${shown}%`, backgroundColor: ACCENT }} />
        <span className="absolute top-1/2 size-5 -translate-x-1/2 -translate-y-1/2 rounded-full border-[3px] bg-[#2b2b2b]" style={{ left: `${shown}%`, borderColor: ACCENT, boxShadow: '0 0 0 2px #2b2b2b inset' }} />
      </span>
      <span className="w-9 rounded border border-white/[0.094] bg-white/[0.061] py-0.5 text-center text-[13px]">{Math.round(shown)}</span>
      <span className="text-[12px]">%</span>
    </div>
  );
}

/** The rule editor page of the app, drawn at the app's native 600x440 size. */
export function RuleEditor({ borderless, expand, lockCursor, audio, volume, borderlessRef, expandRef, lockRef, customRef, trackRef, ...field }: RuleEditorProps) {
  return (
    <div
      className="flex h-full w-full flex-col text-white"
      style={{ fontFamily: font, background: 'radial-gradient(120% 90% at 100% 100%, rgba(120,40,80,0.18), transparent 60%), #202020' }}
    >
      <div className="flex h-10 shrink-0 items-center pl-1">
        <MenuIcon aria-hidden className="mx-2.5 size-4 text-white/80" />
        <img src={assetUrl('/logo-128.png')} alt="" width={18} height={18} className="mr-2.5 rounded" />
        <span className="text-[13px]">{appName}</span>
        <span className="ml-auto flex h-full text-white/90">
          {[MinusIcon, SquareIcon, XIcon].map((Icon, i) => (
            <span key={i} className="grid w-11 place-items-center">
              <Icon aria-hidden className="size-3.5" />
            </span>
          ))}
        </span>
      </div>

      <div className="flex min-h-0 flex-1">
        <div className="flex w-11 shrink-0 flex-col gap-1 p-1">
          <span className="relative grid h-9 place-items-center rounded-md bg-white/[0.061]">
            <span className="absolute left-0 h-4 w-[3px] rounded-sm" style={{ backgroundColor: ACCENT }} />
            <MonitorCogIcon aria-hidden className="size-4" />
          </span>
          <span className="grid h-9 place-items-center">
            <SlidersHorizontalIcon aria-hidden className="size-4" />
          </span>
          <span className="mt-auto grid h-9 place-items-center">
            <SettingsIcon aria-hidden className="size-4" />
          </span>
        </div>

        <div className="min-w-0 flex-1 rounded-tl-xl border-l border-t border-black/10 bg-[rgba(58,58,58,0.3)] px-[18px] pt-3.5">
          <div className="flex items-center gap-1" style={{ fontFamily: display }}>
            <span className="text-[18px] font-semibold tracking-[0.5px] text-white/80">Process rules</span>
            <ChevronRightIcon aria-hidden className="mx-1 size-3 text-white/80" />
            <span className="min-w-0 flex-1 truncate text-[18px] font-semibold tracking-[0.5px]">{field.picked ? field.game.title : 'Add app rule'}</span>
            <span className="ml-3 flex items-center gap-2 text-[13px] text-white/80" style={{ fontFamily: font }}>
              Active
              <ToggleSwitch on />
            </span>
            <Trash2Icon aria-hidden className="ml-2 size-4" />
          </div>

          <p className="mb-1.5 mt-3.5 text-[11px] text-white/80">Executable name</p>
          <ProcessField {...field} />

          <Heading>Video</Heading>
          <Card>
            <Row label="Borderless window" info>
              <ToggleSwitch ref={borderlessRef} on={borderless} />
            </Row>
            <Row label="Always on top">
              <ToggleSwitch on={false} />
            </Row>
            <Row label="Expand to screen">
              <ToggleSwitch ref={expandRef} on={expand} />
            </Row>
          </Card>

          <Heading>Audio</Heading>
          <Card className="py-3">
            <div className="flex items-center justify-between">
              <span className="text-[13px]">In background</span>
              <Segmented value={audio} customRef={customRef} />
            </div>
            {audio === 'custom' ? <Volume value={volume} trackRef={trackRef} /> : null}
          </Card>

          <Heading>Input</Heading>
          <Card className="py-1.5">
            <div className="flex items-center justify-between py-1">
              <span className="leading-tight">
                <span className="block text-[13px]">Lock cursor to window</span>
                <span className="block text-[11px] text-white/60">Alt+Tab to release the cursor.</span>
              </span>
              <ToggleSwitch ref={lockRef} on={lockCursor} />
            </div>
          </Card>
        </div>
      </div>
    </div>
  );
}
