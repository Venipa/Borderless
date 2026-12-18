import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { ImageResponse } from 'takumi-js/response';
import { appName, brandColor } from './shared';

const OG_SIZE = { width: 1200, height: 630 } as const;
const BG = '#0b0b0b';
const FONT = 'Inter Variable';

const pub = (file: string) => readFile(join(process.cwd(), 'public', file));
const dataUrl = async (file: string) => `data:image/png;base64,${(await pub(file)).toString('base64')}`;

const loadAssets = async () => ({
  logo: await dataUrl('logo.png'),
  screenshot: await dataUrl('app-screenshot-1.png'),
});

// Takumi never reads system fonts; the variable Inter file carries every weight.
const loadFonts = async () => [
  {
    name: FONT,
    data: await readFile(join(process.cwd(), 'node_modules/@fontsource-variable/inter/files/inter-latin-wght-normal.woff2')),
  },
];

type Assets = Awaited<ReturnType<typeof loadAssets>>;

const chipStyle = {
  display: 'flex',
  border: '1px solid rgba(255,255,255,0.15)',
  background: 'rgba(255,255,255,0.05)',
  borderRadius: 10,
  padding: '8px 14px',
  fontSize: 19,
  color: '#d4d4d4',
} as const;

const Chips = ({ items, style }: { items: string[]; style?: React.CSSProperties }) => (
  <div style={{ display: 'flex', gap: 10, ...style }}>
    {items.map((item) => (
      <div key={item} style={chipStyle}>
        {item}
      </div>
    ))}
  </div>
);

const Brand = ({ logo, suffix }: { logo: string; suffix?: string }) => (
  <div style={{ display: 'flex', alignItems: 'center', gap: 14, fontSize: 26, fontWeight: 600 }}>
    <img src={logo} alt="" width={52} height={52} style={{ borderRadius: 12 }} />
    <span>{appName}</span>
    {suffix ? <span style={{ color: '#777', fontWeight: 400 }}>{suffix}</span> : null}
  </div>
);

const Root = ({ children }: { children: React.ReactNode }) => (
  <div
    style={{
      display: 'flex',
      position: 'relative',
      width: '100%',
      height: '100%',
      overflow: 'hidden',
      background: BG,
      color: '#fafafa',
      fontFamily: FONT,
    }}
  >
    {children}
  </div>
);

function HomeCard({ logo, screenshot }: Assets) {
  return (
    <Root>
      <div
        style={{
          position: 'absolute',
          inset: 0,
          backgroundImage: 'radial-gradient(60% 80% at 85% 60%, rgba(218,52,119,0.25), transparent 70%)',
        }}
      />
      <div style={{ display: 'flex', flexDirection: 'column', position: 'absolute', left: 72, top: 70, width: 520 }}>
        <Brand logo={logo} />
        <div style={{ marginTop: 44, fontSize: 64, fontWeight: 700, lineHeight: 1.04, letterSpacing: '-0.03em' }}>
          Borderless windowed for any game
        </div>
        <div style={{ marginTop: 20, fontSize: 26, lineHeight: 1.35, color: '#a3a3a3' }}>
          Free Windows app. Rules per game, re-applied automatically.
        </div>
        <Chips items={['Borderless', 'Always on top', 'Cursor lock']} style={{ marginTop: 22 }} />
      </div>
      <img
        src={screenshot}
        alt=""
        width={760}
        style={{
          position: 'absolute',
          left: 640,
          top: 96,
          borderRadius: 14,
          border: '1px solid rgba(255,255,255,0.13)',
          boxShadow: '0 30px 80px rgba(0,0,0,0.8)',
        }}
      />
    </Root>
  );
}

export interface DocsOgInput {
  title: string;
  description?: string;
  /** Sidebar folder or section name. */
  section?: string;
  /** Up to three short labels, normally the page's h2 headings. */
  chips?: string[];
  /** Site host shown top right, e.g. venipa.github.io/Borderless. */
  host?: string;
}

// Cuts at a word boundary.
const clip = (text: string, max: number) =>
  text.length > max ? `${text.slice(0, max).replace(/\s+\S*$/, '').replace(/[,;:.]$/, '')}…` : text;

function DocsCard({ title, description, section = 'Guide', chips = [], host = '', logo }: DocsOgInput & Assets) {
  // Long titles shrink first, then wrap inside the 1000px column.
  const titleSize = title.length <= 18 ? 84 : title.length <= 30 ? 68 : 54;

  return (
    <Root>
      <div style={{ position: 'absolute', left: 0, top: 0, bottom: 0, width: 10, background: brandColor }} />
      <div
        style={{
          position: 'absolute',
          left: 80,
          right: 80,
          top: 64,
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
        }}
      >
        <Brand logo={logo} suffix="/ Docs" />
        <div style={{ fontSize: 22, color: '#777' }}>{host}</div>
      </div>
      <div
        style={{
          position: 'absolute',
          left: 80,
          top: 150,
          bottom: 130,
          width: 1000,
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'center',
        }}
      >
        <div style={{ color: brandColor, fontSize: 24, fontWeight: 600, letterSpacing: '0.08em' }}>
          {section.toUpperCase()}
        </div>
        <div style={{ marginTop: 8, fontSize: titleSize, fontWeight: 700, lineHeight: 1.05, letterSpacing: '-0.03em' }}>
          {title}
        </div>
        {description ? (
          <div style={{ marginTop: 14, fontSize: 30, lineHeight: 1.3, color: '#a3a3a3' }}>{clip(description, 110)}</div>
        ) : null}
      </div>
      {chips.length ? <Chips items={chips.slice(0, 3).map((c) => clip(c, 40))} style={{ position: 'absolute', left: 80, bottom: 56 }} /> : null}
    </Root>
  );
}

const render = async (node: React.ReactElement) =>
  new Uint8Array(await new ImageResponse(node, { ...OG_SIZE, format: 'png', fonts: await loadFonts() }).arrayBuffer());

export async function renderHomeOg(): Promise<Uint8Array> {
  return render(<HomeCard {...await loadAssets()} />);
}

export async function renderDocsOg(input: DocsOgInput): Promise<Uint8Array> {
  return render(<DocsCard {...await loadAssets()} {...input} />);
}
