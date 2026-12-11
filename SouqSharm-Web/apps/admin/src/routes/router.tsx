import { createBrowserRouter, Navigate } from 'react-router';
import { Layout } from '../app/layout';
import { StoresScreen } from '../features/stores';

export const routes = [
  {
    path: '/',
    element: <Layout />,
    children: [
      { index: true, element: <Navigate to="/stores" replace /> },
      { path: 'stores', element: <StoresScreen /> },
    ],
  },
];

export const router = createBrowserRouter(routes, { basename: import.meta.env.BASE_URL });
