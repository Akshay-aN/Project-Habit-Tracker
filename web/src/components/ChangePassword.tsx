import { useState, type FormEvent } from 'react';
import { changePassword, errorText, isSignedOutError } from '../lib/api.ts';

interface ChangePasswordProps {
  email: string;
  onChanged: () => void;
  onCancel: () => void;
  onSessionEnded: () => void;
}

/** The form under Settings → Account → Change password. */
export default function ChangePassword({ email, onChanged, onCancel, onSessionEnded }: ChangePasswordProps) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await changePassword(current, next);
      onChanged();
    } catch (err) {
      if (isSignedOutError(err)) onSessionEnded();
      setError(errorText(err));
      setBusy(false);
    }
  };

  return (
    <form className="change-password" onSubmit={(e) => void submit(e)}>
      {/* Tells password managers whose password this is. */}
      <input type="email" value={email} autoComplete="username" readOnly hidden />
      <label className="auth-field">
        <span>Current password</span>
        <input
          type="password"
          value={current}
          onChange={(e) => setCurrent(e.target.value)}
          autoComplete="current-password"
          required
          autoFocus
        />
      </label>
      <label className="auth-field">
        <span>New password</span>
        <input type="password" value={next} onChange={(e) => setNext(e.target.value)} autoComplete="new-password" minLength={8} required />
      </label>
      <p className="muted">
        At least 8 characters, with a lowercase letter and a digit. You stay signed in here and are signed out elsewhere.
      </p>
      {error && (
        <p className="auth-error" role="alert">
          {error}
        </p>
      )}
      <div className="btn-row">
        <button className="btn" type="submit" disabled={busy}>
          {busy ? 'Please wait…' : 'Save new password'}
        </button>
        <button className="btn ghost" type="button" onClick={onCancel}>
          Cancel
        </button>
      </div>
    </form>
  );
}
