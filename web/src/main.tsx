import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { Auth0Provider } from '@auth0/auth0-react';
import App from './App.tsx';
import AuthGate from './components/AuthGate.tsx';
import '@fontsource-variable/outfit';
import './styles.css';
import { authEnabled, auth0Domain, auth0ClientId, auth0Audience } from './authConfig.ts';

if (!authEnabled) {
  console.warn('Auth0 not configured: running without sign-in, data stored locally (IndexedDB).');
}

const root = document.getElementById('root');
if (!root) throw new Error('Missing #root element');

createRoot(root).render(
  <StrictMode>
    {authEnabled ? (
      <Auth0Provider
        domain={auth0Domain!}
        clientId={auth0ClientId!}
        authorizationParams={{
          redirect_uri: window.location.origin,
          audience: auth0Audience,
          scope: 'openid profile email offline_access',
        }}
        cacheLocation="localstorage"
        useRefreshTokens
      >
        <AuthGate>
          <App />
        </AuthGate>
      </Auth0Provider>
    ) : (
      <App />
    )}
  </StrictMode>
);

if ('serviceWorker' in navigator && import.meta.env.PROD) {
  window.addEventListener('load', () => navigator.serviceWorker.register('./sw.js').catch(console.error));
}
