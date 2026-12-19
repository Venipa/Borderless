/** Shared by the landing FAQ and its FAQPage JSON-LD so the text can't drift. */
export interface Faq {
  q: string;
  a: string;
  /** Substring of `a` that links to a docs page. */
  link?: { text: string; to: string };
}

export const faqs: Faq[] = [
  {
    q: 'How do I make a game borderless windowed?',
    a: "Add a rule for the game's exe or window title, then turn on Borderless window and Expand to screen. Borderless keeps it applied while it runs.",
  },
  {
    q: 'Is Borderless free?',
    a: 'Yes. Borderless is free and open source under the GPL-3.0 license.',
  },
  {
    q: 'Is Borderless an alternative to Borderless Gaming or WindowTop?',
    a: 'Yes, for making windows borderless and keeping them that way per game. See the Alternatives page for how it compares.',
    link: { text: 'Alternatives page', to: 'alternatives' },
  },
  {
    q: 'Does it need administrator rights?',
    a: 'Run Borderless as administrator so it can restyle other windows. Windows does not let a normal process change the windows of programs that run as administrator.',
  },
  {
    q: 'Can it lower game volume in the background?',
    a: 'Yes. Mute the game or set a level from 5 to 100% while it is not in front. You can also set its level while you play, and Borderless fades between the two.',
  },
  {
    q: 'Can it change the resolution for a single game?',
    a: 'Yes. Choose a monitor, resolution and refresh rate in the rule and test it once. Borderless switches while the game runs and changes back when it closes. See Monitor and resolution in the docs.',
    link: { text: 'Monitor and resolution', to: 'usage' },
  },
];

export const faqJsonLd = () => ({
  '@context': 'https://schema.org',
  '@type': 'FAQPage',
  mainEntity: faqs.map(({ q, a }) => ({
    '@type': 'Question',
    name: q,
    acceptedAnswer: { '@type': 'Answer', text: a },
  })),
});
