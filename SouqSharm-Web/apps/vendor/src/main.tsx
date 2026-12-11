import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { RouterProvider } from 'react-router';
import { AppProviders } from './app/providers';
import { runtime } from './app/runtime';
import { router } from './routes/router';
import './styles.css';

const root = document.getElementById('root');
if (!root) throw new Error('index.html has no #root element.');

createRoot(root).render(
  <StrictMode>
    <AppProviders session={runtime.session} transport={runtime.transport}>
      <RouterProvider router={router} />
    </AppProviders>
  </StrictMode>,
);
