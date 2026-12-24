import { useState, type FormEvent } from 'react';
import Icon from './Icon.tsx';
import { errorText, forgotPassword, login, register } from '../lib/api.ts';
import type { AuthUser } from '../types.ts';

interface AuthScreenProps {
  onSignedIn: (user: AuthUser) => void;
  /** Shown above the form, e.g. after the session ended. */
  notice?: string | null;
  /** The notice is good news, e.g. the password was changed. */
  goodNotice?: boolean;
}

type Mode = 'login' | 'register' | 'forgot';

/** Sign-in, sign-up (open registration) and asking for a password-reset email. */
export default function AuthScreen({ onSignedIn, notice, goodNotice }: AuthScreenProps) {
  const [mode, setMode] = useState<Mode>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [sentTo, setSentTo] = useState<string | null>(null);
  const isRegister = mode === 'register';
  const isForgot = mode === 'forgot';

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      if (isForgot) {
        await forgotPassword(email);
        setSentTo(email.trim());
        setBusy(false);
        return;
      }
      onSignedIn(isRegister ? await register(email, password, name) : await login(email, password));
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  };

  const switchMode = (to: Mode) => {
    setMode(to);
    setError(null);
    setSentTo(null);
  };

  return (
    <div className="auth-gate">
      <form className="auth-card card" onSubmit={(e) => void submit(e)}>
        <div className="brand">
          <span className="brand-logo" aria-hidden="true">
            <Icon name="logo" />
          </span>
          <span>Habit Tracker</span>
        </div>
        <h2>{isForgot ? 'Forgot your password?' : isRegister ? 'Create your account' : 'Welcome back'}</h2>
        <p className="muted">
          {isForgot
            ? "Enter your email and we'll send you a link to choose a new one."
            : isRegister
              ? 'Track your habits on every device.'
              : 'Sign in to see your habits, streaks and badges.'}
        </p>
        {notice && !error && mode === 'login' && <p className={goodNotice ? 'auth-ok' : 'auth-error'}>{notice}</p>}

        {isRegister && (
          <label className="auth-field">
            <span>Name (optional)</span>
            <input value={name} onChange={(e) => setName(e.target.value)} autoComplete="name" maxLength={100} />
          </label>
        )}
        <label className="auth-field">
          <span>Email</span>
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" required autoFocus />
        </label>
        {!isForgot && (
          <label className="auth-field">
            <span>Password</span>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              autoComplete={isRegister ? 'new-password' : 'current-password'}
              minLength={isRegister ? 8 : undefined}
              required
            />
            {isRegister && <small className="muted">At least 8 characters, with a lowercase letter and a digit.</small>}
          </label>
        )}
        {isForgot && sentTo && (
          <p className="auth-ok" role="status">
            If {sentTo} has an account, a link is on its way. It works for 1 hour. Check your spam folder too.
          </p>
        )}

        {error && (
          <p className="auth-error" role="alert">
            {error}
          </p>
        )}

        <button type="submit" className="auth-primary" disabled={busy}>
          {busy ? 'Please wait…' : isForgot ? (sentTo ? 'Send again' : 'Send link') : isRegister ? 'Create account' : 'Sign in'}
        </button>
        {mode === 'login' && (
          <button type="button" className="auth-switch" onClick={() => switchMode('forgot')}>
            Forgot password?
          </button>
        )}
        <button type="button" className="auth-switch" onClick={() => switchMode(mode === 'login' ? 'register' : 'login')}>
          {isForgot ? 'Back to sign in' : isRegister ? 'Already have an account? Sign in' : 'New here? Create an account'}
        </button>
      </form>
    </div>
  );
}
