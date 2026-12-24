import { useId, useLayoutEffect, useRef } from 'react';
import Icon, { type IconName } from './Icon.tsx';

export interface ConfirmOptions {
  icon: IconName;
  title: string;
  message: string;
  confirmLabel: string;
  /** Red confirm button and icon, for actions that remove something or cut off access. */
  danger?: boolean;
  /** Only an OK-style button: a message to read, not a question. */
  notice?: boolean;
}

interface ConfirmDialogProps extends ConfirmOptions {
  onConfirm: () => void;
  onCancel: () => void;
}

/** The app's replacement for window.confirm and window.alert. Usually shown through useConfirm. */
export default function ConfirmDialog({ icon, title, message, confirmLabel, danger, notice, onConfirm, onCancel }: ConfirmDialogProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const id = useId();

  // showModal keeps focus inside and starts it on the first button (Cancel); close (before removal) gives it back to the page.
  useLayoutEffect(() => {
    const dialog = ref.current;
    dialog?.showModal();
    return () => dialog?.close();
  }, []);

  return (
    <dialog
      ref={ref}
      className="confirm-dialog"
      role="alertdialog"
      aria-labelledby={`${id}-title`}
      aria-describedby={`${id}-message`}
      onCancel={onCancel}
      onClick={(e) => e.target === e.currentTarget && onCancel()}
    >
      <div className="confirm-body">
        <span className={`confirm-icon ${danger ? 'danger' : ''}`} aria-hidden="true">
          <Icon name={icon} color="currentColor" />
        </span>
        <h2 id={`${id}-title`}>{title}</h2>
        <p id={`${id}-message`} className="muted">
          {message}
        </p>
        <div className="confirm-actions">
          {!notice && (
            <button type="button" className="btn ghost" onClick={onCancel}>
              Cancel
            </button>
          )}
          <button type="button" className={`btn ${danger && !notice ? 'danger' : ''}`} onClick={onConfirm}>
            {confirmLabel}
          </button>
        </div>
      </div>
    </dialog>
  );
}
