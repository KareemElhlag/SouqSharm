import { createBrowserRouter } from 'react-router';
import { Layout } from '../app/layout';
import { HomeRoute } from './home-route';

export const router = createBrowserRouter(
  [{ path: '/', element: <Layout />, children: [{ index: true, element: <HomeRoute /> }] }],
  { basename: import.meta.env.BASE_URL },
);
