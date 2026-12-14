export interface MoneyResponse {
  amount: number
  currency: string
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  traceId?: string
  code?: string
  [key: string]: unknown
}

export interface ValidationProblemDetails extends ProblemDetails {
  errors: Record<string, string[]>
}
