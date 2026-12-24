import { useCallback, useEffect, useState } from 'react';
import App from './App.tsx';
import AuthScreen from './components/AuthScreen.tsx';
import NewPasswordScreen from './components/NewPasswordScreen.tsx';
import { currentUser, errorText, logout } from './lib/api.ts';
import { removePush } from './lib/push.ts';
import { parseResetLink } from './lib/resetLink.ts';
import type { AuthUser } from './types.ts';

type AuthState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'signed-out'; notice: string | null; good?: boolean }
  | { status: 'signed-in'; user: AuthUser };

/** Shows the sign-in screen until there is a session, then the app. */
export default function Root() {
  const [auth, setAuth] = useState<AuthState>({ status: 'loading' });
  const [attempt, setAttempt] = useState(0);
  const [resetLink, setResetLink] = useState(() => parseResetLink(window.location.hash));

  // Opened from a password-reset email. The token is taken out of the address bar and the history.
  useEffect(() => {
    const read = () => {
      const link = parseResetLink(window.location.hash);
      if (!link) return;
      setResetLink(link);
      window.history.replaceState(null, '', window.location.pathname + window.location.search);
    };
    read();
    window.addEventListener('hashchange', read);
    return () => window.removeEventListener('hashchange', read);
  }, []);

  useEffect(() => {
    let cancelled = false;
    currentUser()
      .then((user) => !cancelled && setAuth(user ? { status: 'signed-in', user } : { status: 'signed-out', notice: null }))
      .catch((e: unknown) => !cancelled && setAuth({ status: 'error', message: errorText(e) }));
    return () => {
      cancelled = true;
    };
  }, [attempt]);

  // Stable, so the app doesn't reload its data when this component re-renders.
  const signOut = useCallback(async (allDevices: boolean) => {
    // While still signed in: this browser must not keep getting this user's reminders.
    await removePush().catch(console.error);
    await logout(allDevices).catch(console.error);
    setAuth({ status: 'signed-out', notice: null });
  }, []);
  const sessionEnded = useCallback(() => setAuth({ status: 'signed-out', notice: 'Your session has ended. Please sign in again.' }), []);
  const onSignOut = useCallback((allDevices: boolean) => void signOut(allDevices), [signOut]);

  if (resetLink)
    return (
      <NewPasswordScreen
        key={resetLink.token}
        link={resetLink}
        onCancel={() => setResetLink(null)}
        onDone={() => {
          setResetLink(null);
          setAuth({ status: 'signed-out', notice: 'Your password is changed. Sign in with the new one.', good: true });
        }}
      />
    );
  if (auth.status === 'loading')
    return (
      <div className="center-msg">
        <p>Loading…</p>
      </div>
    );
  if (auth.status === 'error') {
    return (
      <div className="center-msg">
        <p>{auth.message}</p>
        <button
          className="btn"
          onClick={() => {
            setAuth({ status: 'loading' });
            setAttempt((n) => n + 1);
          }}
        >
          Try again
        </button>
      </div>
    );
  }
  if (auth.status === 'signed-out') {
    return <AuthScreen notice={auth.notice} goodNotice={auth.good} onSignedIn={(user) => setAuth({ status: 'signed-in', user })} />;
  }

  return <App key={auth.user.id} user={auth.user} onSignOut={onSignOut} onSessionEnded={sessionEnded} />;
}
