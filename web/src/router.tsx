import { createBrowserRouter, Navigate } from 'react-router-dom'
import { AppLayout } from './components/layout/AppLayout'
import { ProtectedRoute } from './auth/ProtectedRoute'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { CustomersPage } from './features/customers/CustomersPage'
import { CustomerDetailPage } from './features/customers/CustomerDetailPage'
import { CustomerFormPage } from './features/customers/CustomerFormPage'
import { EstimatesListPage } from './features/estimates/EstimatesListPage'
import { EstimateBuilderPage } from './features/estimates/EstimateBuilderPage'
import { JobsListPage } from './features/jobs/JobsListPage'
import { JobDetailPage } from './features/jobs/JobDetailPage'
import { SchedulePage } from './features/schedule/SchedulePage'
import { InvoicesListPage } from './features/invoices/InvoicesListPage'
import { InvoiceDetailPage } from './features/invoices/InvoiceDetailPage'

export const router = createBrowserRouter([
  { path: "/login", element: <LoginPage /> },
  {
    element: <ProtectedRoute />,
    children: [
      {
        element: <AppLayout />,
        children: [
          { index: true, element: <Navigate to="/schedule" replace /> },
          { path: "customers", element: <CustomersPage /> },
          { path: "customers/new", element: <CustomerFormPage /> },
          { path: "customers/:id", element: <CustomerDetailPage /> },
          { path: "customers/:id/edit", element: <CustomerFormPage /> },
          { path: "estimates", element: <EstimatesListPage /> },
          { path: "estimates/new", element: <EstimateBuilderPage /> },
          { path: "estimates/:id/edit", element: <EstimateBuilderPage /> },
          { path: "jobs", element: <JobsListPage /> },
          { path: "jobs/:id", element: <JobDetailPage /> },
          { path: "schedule", element: <SchedulePage /> },
          { path: "invoices", element: <InvoicesListPage /> },
          { path: "invoices/:id", element: <InvoiceDetailPage /> },
        ],
      },
    ],
  },
  { path: "*", element: <NotFoundPage /> },
]);