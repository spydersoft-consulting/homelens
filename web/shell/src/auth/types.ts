/** GET /api/v1/devices. */
export interface Device {
  id: string;
  name: string;
  profile: string | null;
  createdAt: string;
  lastSeenAt: string;
  pages: string[];
  theme: string | null;
  background: string | null;
  backgroundOffFrom: string | null;
  backgroundOffTo: string | null;
  idleSeconds?: number | null;
  scale?: number | null;
  nightFrom: string | null;
  nightTo: string | null;
  nightBrightness: number;
  canInteract: boolean;
}

/** GET /api/v1/session. */
export interface Session {
  admin: boolean;
  device: Device | null;
  signIn: { oidc: boolean; password: boolean };
}
