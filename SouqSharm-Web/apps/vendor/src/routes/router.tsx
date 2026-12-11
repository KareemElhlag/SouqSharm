import { createBrowserRouter } from 'react-router';
import { Layout } from '../app/layout';
import { DashboardScreen } from '../features/dashboard/dashboard-screen';
import { FilesScreen } from '../features/files/files-screen';
import { NotificationsScreen } from '../features/notifications/notifications-screen';
import { OffersScreen } from '../features/offers/offers-screen';
import { OrderDetailScreen } from '../features/orders/order-detail-screen';
import { OrdersScreen } from '../features/orders/orders-screen';
import { ProductDetailScreen } from '../features/products/product-detail-screen';
import { ProductsScreen } from '../features/products/products-screen';
import { ReviewsScreen } from '../features/reviews/reviews-screen';
import { StockScreen } from '../features/stock/stock-screen';
import { StoreScreen } from '../features/store/store-screen';

export const routes = [
  {
    path: '/',
    element: <Layout />,
    children: [
      { index: true, element: <DashboardScreen /> },
      { path: 'store', element: <StoreScreen /> },
      { path: 'products', element: <ProductsScreen /> },
      { path: 'products/:id', element: <ProductDetailScreen /> },
      { path: 'stock', element: <StockScreen /> },
      { path: 'offers', element: <OffersScreen /> },
      { path: 'orders', element: <OrdersScreen /> },
      { path: 'orders/:id', element: <OrderDetailScreen /> },
      { path: 'reviews', element: <ReviewsScreen /> },
      { path: 'files', element: <FilesScreen /> },
      { path: 'notifications', element: <NotificationsScreen /> },
    ],
  },
];

export const router = createBrowserRouter(routes, { basename: import.meta.env.BASE_URL });
