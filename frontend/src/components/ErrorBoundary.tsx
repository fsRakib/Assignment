import { Component, type ErrorInfo, type ReactNode } from 'react'

/** Last line of defence: a rendering bug shows a message and a reload button, never a blank page. */
export default class ErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error(error, info.componentStack)
  }

  render() {
    if (!this.state.failed) return this.props.children
    return (
      <div className="fatal">
        <h1>Something went wrong</h1>
        <p>The page hit an unexpected problem. Your saved data is safe. Reload to continue.</p>
        <button type="button" className="btn btn-primary" onClick={() => window.location.reload()}>Reload</button>
      </div>
    )
  }
}
