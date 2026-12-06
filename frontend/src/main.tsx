import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import App from './App'
import { BranchProvider } from './branch/BranchProvider'
import ErrorBoundary from './components/ErrorBoundary'
import './index.css'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ErrorBoundary>
      <BrowserRouter>
        <BranchProvider>
          <App />
        </BranchProvider>
      </BrowserRouter>
    </ErrorBoundary>
  </StrictMode>,
)
