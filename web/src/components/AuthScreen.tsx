import { useState, type FormEvent } from 'react';
import Icon from './Icon.tsx';
import { errorText, login, register } from '../lib/api.ts';
import type { AuthUser } from '../types.ts';

interface AuthScreenProps {
  onSignedIn: (user: AuthUser) => void;
  /** Shown above the form, e.g. after the session ended. */
  notice?: string | null;
}

/** Sign-in and sign-up (open registration). */
export default function AuthScreen({ onSignedIn, notice }: AuthScreenProps) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const isRegister = mode === 'register';

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      onSignedIn(isRegister ? await register(email, password, name) : await login(email, password));
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  };

  const switchMode = () => {
    setMode(isRegister ? 'login' : 'register');
    setError(null);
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
        <h2>{isRegister ? 'Create your account' : 'Welcome back'}</h2>
        <p className="muted">{isRegister ? 'Track your habits on every device.' : 'Sign in to see your habits, streaks and badges.'}</p>
        {notice && !error && <p className="auth-error">{notice}</p>}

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

        {error && (
          <p className="auth-error" role="alert">
            {error}
          </p>
        )}

        <button type="submit" className="auth-primary" disabled={busy}>
          {busy ? 'Please wait…' : isRegister ? 'Create account' : 'Sign in'}
        </button>
        <button type="button" className="auth-switch" onClick={switchMode}>
          {isRegister ? 'Already have an account? Sign in' : 'New here? Create an account'}
        </button>
      </form>
    </div>
  );
}
