import SlaManagementPage from "../pages/SlaManagementPage";
import ReportsPage from "../pages/ReportsPage";
import DepartmentManagementPage from "../pages/DepartmentManagementPage";
import NotificationsPage from "../pages/NotificationsPage";
import { BrowserRouter, Routes, Route, Navigate } from "react-router-dom";

import LoginPage from "../pages/LoginPage";
import RegisterPage from "../pages/RegisterPage";
import TicketListPage from "../pages/TicketListPage";
import DashboardPage from "../pages/DashboardPage";
import CreateTicketPage from "../pages/CreateTicketPage";
import UserManagementPage from "../pages/UserManagementPage";
import TechnicianPerformancePage from "../pages/TechnicianPerformancePage";

import ProtectedRoute from "./ProtectedRoute";

function AppRoutes() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<Navigate to="/login" replace />} />

        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />

        <Route
          path="/dashboard"
          element={
            <ProtectedRoute>
              <DashboardPage />
            </ProtectedRoute>
          }
        />

        <Route
          path="/incidents"
          element={
            <ProtectedRoute>
              <TicketListPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/tickets"
          element={
            <ProtectedRoute>
              <TicketListPage />
            </ProtectedRoute>
          }
        />

        <Route
          path="/create-incident"
          element={
            <ProtectedRoute>
              <CreateTicketPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/create-ticket"
          element={
            <ProtectedRoute>
              <CreateTicketPage />
            </ProtectedRoute>
          }
        />

        <Route
          path="/users"
          element={
            <ProtectedRoute requiredRole="Admin">
              <UserManagementPage />
            </ProtectedRoute>
          }
        />

        <Route
          path="/analytics"
          element={
            <ProtectedRoute requiredRole="Admin">
              <TechnicianPerformancePage />
            </ProtectedRoute>
          }
        />

        <Route path="/sla" element={<ProtectedRoute requiredRole="Admin"><SlaManagementPage /></ProtectedRoute>} />
        <Route path="/reports" element={<ProtectedRoute requiredRole="Admin"><ReportsPage /></ProtectedRoute>} />
        <Route path="/departments" element={<ProtectedRoute requiredRole="Admin"><DepartmentManagementPage /></ProtectedRoute>} />
        <Route path="/notifications" element={<ProtectedRoute><NotificationsPage /></ProtectedRoute>} />

        <Route path="*" element={<Navigate to="/login" replace />} />
      </Routes>
    </BrowserRouter>
  );
}

export default AppRoutes;
