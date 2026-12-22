import { useAuth0 } from '@auth0/auth0-react';
import type { ReactNode } from 'react';
import { setTokenGetter } from '../storage/apiRepository.ts';

export default function AuthGate({ children }: { children: ReactNode }) {
  const { isAuthenticated, isLoading, error, loginWithRedirect, logout, getAccessTokenSilently, user } = useAuth0();

  if (isLoading) {
    return (
      <div className="center-msg">
        <p>Signing you in…</p>
      </div>
    );
  }

  if (error) {
    return (
      <div className="center-msg">
        <p>Sign-in error: {error.message}</p>
        <button type="button" className="auth-primary" onClick={() => loginWithRedirect()}>
          Try again
        </button>
      </div>
    );
  }

  if (!isAuthenticated) {
    return (
      <div className="auth-gate">
        <div className="auth-card card">
          <h2>Welcome to Habit Tracker</h2>
          <p className="muted">Sign in to sync your habits across every device.</p>
          <button type="button" className="auth-primary" onClick={() => loginWithRedirect()}>
            Sign in with Auth0
          </button>
        </div>
      </div>
    );
  }

  // Install the token getter so apiRepository can attach Bearer tokens.
  // Done during render (idempotent module-level set) so children's first-paint
  // effects see a configured getter.
  setTokenGetter(() => getAccessTokenSilently().then((t) => t ?? null));

  return (
    <>
      {children}
      <button
        type="button"
        className="auth-signout"
        title={user?.email ? `Sign out (${user.email})` : 'Sign out'}
        onClick={() => logout({ logoutParams: { returnTo: window.location.origin } })}
      >
        Sign out
      </button>
    </>
  );
}
