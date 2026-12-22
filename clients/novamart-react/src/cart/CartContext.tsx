import { createContext, useContext, useMemo, useReducer, type Dispatch, type ReactNode } from 'react'
import type { Product } from '../api/types'

export interface CartLine { product: Product; quantity: number }
type Action = { type: 'add'; product: Product } | { type: 'clear' } // DISCRIMINATED UNION

// REDUCER: a pure function (old state, action) => new state. The same idea as Redux.
function cartReducer(lines: CartLine[], action: Action): CartLine[] {
  switch (action.type) {
    case 'add':
      return lines.some((l) => l.product.id === action.product.id)
        ? lines.map((l) => (l.product.id === action.product.id ? { ...l, quantity: l.quantity + 1 } : l))
        : [...lines, { product: action.product, quantity: 1 }] // never mutate state
    case 'clear':
      return []
  }
}

const CartContext = createContext<{ lines: CartLine[]; total: number; dispatch: Dispatch<Action> } | null>(null)

export function CartProvider({ children }: { children: ReactNode }) {
  const [lines, dispatch] = useReducer(cartReducer, [])
  // useMemo: recalculate only when the lines change.
  const total = useMemo(() => lines.reduce((sum, l) => sum + l.product.price * l.quantity, 0), [lines])
  return <CartContext value={{ lines, total, dispatch }}>{children}</CartContext>
}

export function useCart() {
  const cart = useContext(CartContext)
  if (!cart) throw new Error('useCart must be used inside CartProvider')
  return cart
}
