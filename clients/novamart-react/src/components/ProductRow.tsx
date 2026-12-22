import { memo } from 'react'
import type { Product } from '../api/types'

export const inr = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' })

interface Props {
  product: Product
  stock: number
  canBuy: boolean
  isAdmin: boolean
  onAdd: (p: Product) => void
  onRaise: (p: Product) => void
  onDelete: (p: Product) => void
}

// React.memo: the row re-renders only when its props change.
export const ProductRow = memo(function ProductRow({ product, stock, canBuy, isAdmin, onAdd, onRaise, onDelete }: Props) {
  return (
    <tr>
      <td>{product.name}</td>
      <td>{product.category}</td>
      <td>{inr.format(product.price)}</td>
      <td>{product.type === 'Digital' ? '-' : stock}</td>
      <td>
        {canBuy && <button onClick={() => onAdd(product)}>Add to cart</button>}
        {isAdmin && <button onClick={() => onRaise(product)}>+10%</button>}
        {isAdmin && <button onClick={() => onDelete(product)}>Delete</button>}
      </td>
    </tr>
  )
})
