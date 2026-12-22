import { useEffect, useState } from 'react'

// Returns the value only after it has stopped changing for "delay" milliseconds.
export function useDebounce<T>(value: T, delay = 300) {
  const [debounced, setDebounced] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay)
    return () => clearTimeout(timer) // CLEANUP runs before the next effect and on unmount
  }, [value, delay])
  return debounced
}
