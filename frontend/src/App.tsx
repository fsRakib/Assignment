import { Navigate, Route, Routes } from 'react-router-dom'
import Layout from './components/Layout'
import SetupPage from './pages/SetupPage'

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Navigate to="/students" replace />} />
        <Route path="/setup" element={<SetupPage />} />
        <Route path="*" element={<p className="empty">Page not found.</p>} />
      </Route>
    </Routes>
  )
}
