/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Public site URL incl. base path, injected by vite.config.ts. */
  readonly VITE_SITE_URL: string;
}
