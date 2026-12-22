// Auth0 is optional. When the VITE_AUTH0_* variables are not all set, the app
// runs without sign-in and keeps data locally in IndexedDB (the API needs a token).
export const auth0Domain = import.meta.env.VITE_AUTH0_DOMAIN as string | undefined;
export const auth0ClientId = import.meta.env.VITE_AUTH0_CLIENT_ID as string | undefined;
export const auth0Audience = import.meta.env.VITE_AUTH0_AUDIENCE as string | undefined;

export const authEnabled = Boolean(auth0Domain && auth0ClientId && auth0Audience);
