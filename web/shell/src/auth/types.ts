/** GET /api/v1/devices. */
export interface Device {
  id: string;
  name: string;
  profile: string | null;
  createdAt: string;
  lastSeenAt: string;
  layoutId: string | null;
  canInteract: boolean;
}

/** GET /api/v1/session. */
export interface Session {
  admin: boolean;
  device: Device | null;
  signIn: { oidc: boolean; password: boolean };
}
