import { lazy, Suspense } from 'react'
import { NavLink, Route, Routes, useNavigate } from 'react-router'
import { ProtectedRoute, useAuth } from './auth/AuthContext'
import { useCart } from './cart/CartContext'
import { LoginPage } from './pages/LoginPage'
import { ProductsPage } from './pages/ProductsPage'

// CODE SPLITTING: these pages are downloaded only when opened.
const OrdersPage = lazy(() => import('./pages/OrdersPage').then((m) => ({ default: m.OrdersPage })))
const SessionsPage = lazy(() => import('./pages/SessionsPage').then((m) => ({ default: m.SessionsPage })))

export default function App() {
  const { user, logout } = useAuth()
  const { lines } = useCart()
  const navigate = useNavigate()

  return (
    <>
      <nav>
        <NavLink to="/">Products</NavLink>
        <NavLink to="/orders">Orders ({lines.length})</NavLink>
        {user ? (
          <>
            <NavLink to="/sessions">Sessions</NavLink>
            <button onClick={() => logout().then(() => navigate('/login'))}>Logout {user.email}</button>
          </>
        ) : (
          <NavLink to="/login">Sign in</NavLink>
        )}
      </nav>
      <main>
        <Suspense fallback={<p>Loading...</p>}>
          <Routes>
            <Route path="/" element={<ProductsPage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/orders" element={<ProtectedRoute><OrdersPage /></ProtectedRoute>} />
            <Route path="/sessions" element={<ProtectedRoute><SessionsPage /></ProtectedRoute>} />
          </Routes>
        </Suspense>
      </main>
    </>
  )
}
