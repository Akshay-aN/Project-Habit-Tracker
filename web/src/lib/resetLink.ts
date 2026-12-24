/** What a password-reset email's link carries: …/#reset-password?user=…&token=… (see Email/PasswordResetMailer.cs). */
export interface ResetLink {
  user: string;
  token: string;
}

export function parseResetLink(hash: string): ResetLink | null {
  const start = '#reset-password?';
  if (!hash.startsWith(start)) return null;
  const q = new URLSearchParams(hash.slice(start.length));
  const user = q.get('user');
  const token = q.get('token');
  return user && token ? { user, token } : null;
}
