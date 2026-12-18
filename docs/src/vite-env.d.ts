/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Public site URL incl. base path, injected by vite.config.ts. */
  readonly VITE_SITE_URL: string;
  /** Rybbit site id from RYBBIT_SITE_ID at build time; empty = no analytics. */
  readonly VITE_RYBBIT_SITE_ID: string;
}
