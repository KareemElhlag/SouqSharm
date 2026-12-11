import { createBrowserRouter } from 'react-router';
import { Layout } from '../app/layout';
import { OffersScreen } from '../features/catalog/offers-screen';
import { ProductCategoriesScreen } from '../features/catalog/product-categories-screen';
import { ProductDetailScreen } from '../features/catalog/product-detail-screen';
import { ProductsScreen } from '../features/catalog/products-screen';
import { DashboardScreen } from '../features/dashboard/dashboard-screen';
import { NotificationsScreen } from '../features/notifications/notifications-screen';
import { OrderDetailScreen } from '../features/orders/order-detail-screen';
import { OrdersScreen } from '../features/orders/orders-screen';
import { StaffScreen } from '../features/people/staff-screen';
import { UserDetailScreen } from '../features/people/user-detail-screen';
import { UsersScreen } from '../features/people/users-screen';
import { AuditScreen } from '../features/platform/audit-screen';
import { SettingsScreen } from '../features/platform/settings-screen';
import { ReviewsScreen } from '../features/reviews/reviews-screen';
import { ReviewQueueScreen } from '../features/stores/review-queue-screen';
import { StoreCategoriesScreen } from '../features/stores/store-categories-screen';
import { StoreDetailScreen } from '../features/stores/store-detail-screen';
import { StoresScreen } from '../features/stores';

export const routes = [
  {
    path: '/',
    element: <Layout />,
    children: [
      { index: true, element: <DashboardScreen /> },
      { path: 'stores', element: <StoresScreen /> },
      { path: 'stores/review', element: <ReviewQueueScreen /> },
      { path: 'stores/:id', element: <StoreDetailScreen /> },
      { path: 'store-categories', element: <StoreCategoriesScreen /> },
      { path: 'products', element: <ProductsScreen /> },
      { path: 'products/:id', element: <ProductDetailScreen /> },
      { path: 'offers', element: <OffersScreen /> },
      { path: 'product-categories', element: <ProductCategoriesScreen /> },
      { path: 'orders', element: <OrdersScreen /> },
      { path: 'orders/:id', element: <OrderDetailScreen /> },
      { path: 'users', element: <UsersScreen /> },
      { path: 'users/:id', element: <UserDetailScreen /> },
      { path: 'staff', element: <StaffScreen /> },
      { path: 'reviews', element: <ReviewsScreen /> },
      { path: 'settings', element: <SettingsScreen /> },
      { path: 'audit', element: <AuditScreen /> },
      { path: 'notifications', element: <NotificationsScreen /> },
    ],
  },
];

export const router = createBrowserRouter(routes, { basename: import.meta.env.BASE_URL });
