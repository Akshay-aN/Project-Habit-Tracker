import { useState, type FormEvent } from 'react';
import Icon from './Icon.tsx';
import { errorText, resetPassword } from '../lib/api.ts';
import type { ResetLink } from '../lib/resetLink.ts';

interface NewPasswordScreenProps {
  link: ResetLink;
  onDone: () => void;
  onCancel: () => void;
}

/** Opened by the link in a password-reset email. */
export default function NewPasswordScreen({ link, onDone, onCancel }: NewPasswordScreenProps) {
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await resetPassword(link, password);
      onDone();
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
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
        <h2>Choose a new password</h2>
        <p className="muted">You will be signed out on all your devices.</p>
        <label className="auth-field">
          <span>New password</span>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="new-password"
            minLength={8}
            required
            autoFocus
          />
          <small className="muted">At least 8 characters, with a lowercase letter and a digit.</small>
        </label>
        {error && (
          <p className="auth-error" role="alert">
            {error}
          </p>
        )}
        <button type="submit" className="auth-primary" disabled={busy}>
          {busy ? 'Please wait…' : 'Save new password'}
        </button>
        <button type="button" className="auth-switch" onClick={onCancel}>
          Back to sign in
        </button>
      </form>
    </div>
  );
}
