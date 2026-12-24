import { useCallback, useState, type ReactNode } from 'react';
import ConfirmDialog, { type ConfirmOptions } from '../components/ConfirmDialog.tsx';

/**
 * In-app confirmations: `if (await ask({ … }))`. Render the returned `dialog` somewhere in the component.
 * Resolves to true on confirm and false on Cancel, Esc or a click outside.
 */
export function useConfirm(): { ask: (options: ConfirmOptions) => Promise<boolean>; dialog: ReactNode } {
  const [open, setOpen] = useState<{ options: ConfirmOptions; answer: (yes: boolean) => void } | null>(null);

  const ask = useCallback((options: ConfirmOptions) => new Promise<boolean>((answer) => setOpen({ options, answer })), []);

  const close = (yes: boolean) => {
    open?.answer(yes);
    setOpen(null);
  };
  const dialog = open && <ConfirmDialog {...open.options} onConfirm={() => close(true)} onCancel={() => close(false)} />;

  return { ask, dialog };
}
