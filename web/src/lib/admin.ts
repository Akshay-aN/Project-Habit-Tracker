// Admin-only API calls: User Management and the User Progress Dashboard (/api/admin, Admin role).
import { request, send } from './api.ts';
import type { AdminDashboard, AdminUser, AdminUserDetail } from '../types.ts';

export const listUsers = () => request<AdminUser[]>('/admin/users');
export const userDetail = (id: string) => request<AdminUserDetail>(`/admin/users/${encodeURIComponent(id)}`);
export const dashboard = () => request<AdminDashboard>('/admin/dashboard');

export const createUser = (u: { email: string; password: string; displayName: string; admin: boolean }) =>
  send<AdminUser>('POST', '/admin/users', u);
export const updateUser = (id: string, u: { email?: string; displayName?: string }) =>
  send<AdminUser>('PUT', `/admin/users/${encodeURIComponent(id)}`, u);
export const setAdmin = (id: string, admin: boolean) => send<AdminUser>('PUT', `/admin/users/${encodeURIComponent(id)}/role`, { admin });
export const deactivate = (id: string) => send<AdminUser>('POST', `/admin/users/${encodeURIComponent(id)}/deactivate`);
export const activate = (id: string) => send<AdminUser>('POST', `/admin/users/${encodeURIComponent(id)}/activate`);
export const resetPassword = (id: string, password: string) =>
  send('POST', `/admin/users/${encodeURIComponent(id)}/reset-password`, { password });
export const deleteUser = (id: string) => send('DELETE', `/admin/users/${encodeURIComponent(id)}`);
