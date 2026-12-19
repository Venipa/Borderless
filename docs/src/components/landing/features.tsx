import { Link } from '@tanstack/react-router';
import {
  ArrowLeftRightIcon,
  EyeOffIcon,
  GaugeIcon,
  KeyboardIcon,
  LockIcon,
  MenuIcon,
  MaximizeIcon,
  PinIcon,
  ScanSearchIcon,
  SquareDashedIcon,
  TerminalSquareIcon,
  Volume1Icon,
  type LucideIcon,
} from 'lucide-react';
import { Crop } from './crop';

interface Box {
  x: number;
  y: number;
  width: number;
  height: number;
}

interface Tile {
  title: string;
  text: string;
  /** Docs page and heading id. */
  page?: 'features' | 'usage';
  anchor: string;
  crop?: { file: string; alt: string; box: Box };
  icon?: LucideIcon;
  /** Spans two columns, and two rows on large screens. */
  wide?: boolean;
}

// Order matters: on large screens each wide tile fills a 2x2 block beside four small tiles.
const tiles: Tile[] = [
  {
    title: 'Game volume',
    text: 'One level in front, another in the background, with a fade in between. Or just mute the game while it is not in front.',
    page: 'usage',
    anchor: 'game-volume',
    wide: true,
    crop: {
      file: '/app-screenshot-3.webp',
      alt: 'Audio card with Off, Mute and Custom buttons, 80% volume in front and 20% in the background',
      box: { x: 253, y: 533, width: 404, height: 136 },
    },
  },
  { title: 'Borderless', text: 'Re-applied if the game restores its frame.', anchor: 'window--video', icon: SquareDashedIcon },
  { title: 'Cursor lock', text: 'Locked to the focused window. Alt+Tab releases it.', anchor: 'input--audio', icon: LockIcon },
  { title: 'Always on top', text: 'Keep the window above everything else.', anchor: 'window--video', icon: PinIcon },
  { title: 'Expand to screen', text: 'Fill the current monitor, or set a custom position and size.', anchor: 'window--video', icon: MaximizeIcon },
  { title: 'Process picker and regex', text: 'Pick from running processes, or match the title with a regex.', anchor: 'matching', icon: ScanSearchIcon },
  { title: 'Tray and autostart', text: 'Starts with Windows, lives in the tray, closes to tray.', anchor: 'app', icon: TerminalSquareIcon },
  {
    title: 'Rules by title or executable',
    text: 'One rule per game. Enable or disable each one and see its live status.',
    anchor: 'matching',
    wide: true,
    crop: {
      file: '/app-screenshot-2.webp',
      alt: 'List of process rules for ELDEN RING, Cyberpunk 2077 and other games',
      box: { x: 253, y: 220, width: 823, height: 260 },
    },
  },
  { title: 'Hide cursor', text: 'Hidden while the game has focus. Alt+Tab shows it again.', anchor: 'input--audio', icon: EyeOffIcon },
  { title: 'Remove game menus', text: 'Strips the window menu bar while the rule is active.', anchor: 'input--audio', icon: MenuIcon },
  {
    title: 'Monitor and resolution',
    text: 'Choose the monitor, resolution and refresh rate per game. Your normal mode comes back when the game closes.',
    page: 'usage',
    anchor: 'monitor-and-resolution',
    wide: true,
    crop: {
      file: '/app-screenshot-3.webp',
      alt: 'Map of two monitors with a resolution of 1920 × 1080 and a refresh rate of 144 Hz',
      box: { x: 254, y: 206, width: 402, height: 220 },
    },
  },
  { title: 'Hotkeys', text: 'Switch borderless, cursor lock or volume without leaving the game.', page: 'usage', anchor: 'hotkeys', icon: KeyboardIcon },
  { title: 'Lower other apps', text: 'Music or a browser fades down while you play.', page: 'usage', anchor: 'lower-other-apps', icon: Volume1Icon },
  { title: 'Priority and power plan', text: 'Set while the game is in front, and back to normal afterwards.', page: 'usage', anchor: 'process-priority-and-power-plan', icon: GaugeIcon },
  { title: 'Import and export', text: 'Back up your rules or move them to another PC.', page: 'usage', anchor: 'back-up-or-move-your-rules', icon: ArrowLeftRightIcon },
];

export function Features() {
  return (
    <section aria-labelledby="features-title" className="mx-auto w-full max-w-6xl px-4 py-14 lg:py-20">
      <h2 id="features-title" className="text-3xl font-semibold tracking-tight text-balance">
        Everything a game window needs
      </h2>
      <p className="mt-3 max-w-2xl text-fd-muted-foreground text-pretty">
        Rules match a window by title or executable. While Borderless runs, the styles stay applied.
      </p>

      <ul className="mt-10 grid gap-4 md:grid-cols-2 lg:grid-cols-4">
        {tiles.map(({ title, text, page = 'features', anchor, crop, icon: Icon, wide }) => (
          <li key={title} className={wide ? 'md:col-span-2 lg:row-span-2' : undefined}>
            <Link
              to="/docs/$/"
              params={{ _splat: page }}
              hash={anchor}
              className={`flex h-full flex-col gap-4 rounded-2xl border border-fd-border bg-fd-card p-5 transition-colors hover:bg-fd-accent/60 motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring`}
            >
              {crop ? (
                <Crop {...crop} className="overflow-hidden rounded-lg border border-fd-border bg-black/40" />
              ) : null}
              {Icon ? <Icon aria-hidden className="size-5 text-fd-primary" /> : null}
              <div>
                <h3 className="font-semibold tracking-tight">{title}</h3>
                <p className="mt-1 text-sm text-fd-muted-foreground text-pretty">{text}</p>
              </div>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
