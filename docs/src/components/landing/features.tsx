import { Link } from '@tanstack/react-router';
import {
  EyeOffIcon,
  LockIcon,
  MenuIcon,
  MaximizeIcon,
  PinIcon,
  ScanSearchIcon,
  SquareDashedIcon,
  TerminalSquareIcon,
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
  /** Heading id on the features docs page. */
  anchor: string;
  crop?: { file: string; alt: string; box: Box };
  icon?: LucideIcon;
  /** Spans two columns, and two rows on large screens. */
  wide?: boolean;
}

// Order matters: on large screens each wide tile fills a 2x2 block beside four small tiles.
const tiles: Tile[] = [
  {
    title: 'Background audio',
    text: 'Mute the game or lower it to 5–100% while it is not in front. Your mixer level comes back when it is.',
    anchor: 'input--audio',
    wide: true,
    crop: {
      file: '/app-screenshot-1.webp',
      alt: 'Audio card with Off, Mute and Custom buttons and a volume slider at 20%',
      box: { x: 253, y: 573, width: 407, height: 137 },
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
      box: { x: 253, y: 190, width: 823, height: 250 },
    },
  },
  { title: 'Hide cursor', text: 'Hidden while the game has focus. Alt+Tab shows it again.', anchor: 'input--audio', icon: EyeOffIcon },
  { title: 'Remove game menus', text: 'Strips the window menu bar while the rule is active.', anchor: 'input--audio', icon: MenuIcon },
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
        {tiles.map(({ title, text, anchor, crop, icon: Icon, wide }) => (
          <li key={title} className={wide ? 'md:col-span-2 lg:row-span-2' : undefined}>
            <Link
              to="/docs/$/"
              params={{ _splat: 'features' }}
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
