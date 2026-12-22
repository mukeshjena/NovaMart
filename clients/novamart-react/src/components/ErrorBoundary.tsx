import { Component, type ErrorInfo, type ReactNode } from 'react'

// ERROR BOUNDARY: still the one job that needs a CLASS component.
export class ErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false }

  static getDerivedStateFromError() { return { failed: true } }

  componentDidCatch(error: Error, info: ErrorInfo) { console.error(error, info.componentStack) }

  render() {
    return this.state.failed ? <p className="error">Something went wrong. Reload the page.</p> : this.props.children
  }
}
