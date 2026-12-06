import { Navigate, Route, Routes } from 'react-router-dom'
import Layout from './components/Layout'
import CollectionsPage from './pages/CollectionsPage'
import EnrollPage from './pages/EnrollPage'
import SetupPage from './pages/SetupPage'
import StudentDetailPage from './pages/StudentDetailPage'
import StudentsPage from './pages/StudentsPage'

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Navigate to="/students" replace />} />
        <Route path="/students" element={<StudentsPage />} />
        <Route path="/students/:studentId" element={<StudentDetailPage />} />
        <Route path="/enroll" element={<EnrollPage />} />
        <Route path="/collections" element={<CollectionsPage />} />
        <Route path="/setup" element={<SetupPage />} />
        <Route path="*" element={<p className="empty">Page not found.</p>} />
      </Route>
    </Routes>
  )
}
