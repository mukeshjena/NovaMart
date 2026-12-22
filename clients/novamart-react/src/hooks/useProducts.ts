import { useCallback, useEffect, useState } from 'react'
import { api } from '../api/client'
import type { PagedResult, Product } from '../api/types'

export function useProducts(term: string, page: number) {
  const [data, setData] = useState<PagedResult<Product> | null>(null)
  const [error, setError] = useState('')
  const [version, setVersion] = useState(0)

  useEffect(() => {
    const controller = new AbortController() // cancels an outdated request (avoids race conditions)
    api<PagedResult<Product>>('/api/products/search', {
      method: 'QUERY',
      body: { term, page, pageSize: 5, categories: [], sortBy: 'name', descending: false },
      signal: controller.signal,
    })
      .then((result) => { setData(result); setError('') })
      .catch((e: Error) => { if (e.name !== 'AbortError') setError('Could not load products.') })
    return () => controller.abort()
  }, [term, page, version]) // DEPENDENCY ARRAY: run again when one of these changes

  const reload = useCallback(() => setVersion((v) => v + 1), [])
  return { data, error, reload }
}
