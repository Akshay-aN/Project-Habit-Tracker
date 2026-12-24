import { describe, expect, it } from 'vitest';
import { parseResetLink } from './resetLink.ts';

describe('password-reset links', () => {
  it('reads the user and the token, whose + / = are encoded', () => {
    expect(parseResetLink(`#reset-password?user=u-1&token=${encodeURIComponent('CfDJ8+a/b==')}`)).toEqual({
      user: 'u-1',
      token: 'CfDJ8+a/b==',
    });
  });

  it('ignores other addresses and incomplete links', () => {
    expect(parseResetLink('')).toBeNull();
    expect(parseResetLink('#today')).toBeNull();
    expect(parseResetLink('#reset-password?user=u-1')).toBeNull();
  });
});
