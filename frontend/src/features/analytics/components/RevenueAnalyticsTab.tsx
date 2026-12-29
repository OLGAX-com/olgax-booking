import Alert from "../../../components/ui/Alert"
import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import DataTable, { type DataTableColumn } from "../../../components/ui/DataTable"
import EmptyState from "../../../components/ui/EmptyState"
import { formatCurrency } from "../../../lib/format"
import type {
  CurrencyRevenueSummary,
  PaymentMethodBreakdownItem,
  RevenueAnalyticsResponse,
} from "../types"

interface RevenueAnalyticsTabProps {
  data: RevenueAnalyticsResponse
  loading?: boolean
}

interface MetricCardItem {
  label: string
  value: string
  hint: string
  accent?: "primary" | "success" | "warning" | "neutral"
}

function buildCurrencyCards(summary: CurrencyRevenueSummary): MetricCardItem[] {
  const fmt = (amount: number) =>
    formatCurrency(amount, { currency: summary.currency })

  return [
    {
      label: "Net Collected",
      value: fmt(summary.netCollected),
      hint: `${summary.succeededPaymentCount} succeeded payments minus ${summary.refundCount} refunds`,
      accent: "primary",
    },
    {
      label: "Gross Collected",
      value: fmt(summary.grossCollected),
      hint: `Full: ${fmt(summary.fullPaymentsCollected)} · Deposits: ${fmt(summary.depositsCollected)} · Balance: ${fmt(summary.balanceCollected)}`,
      accent: "success",
    },
    {
      label: "Total Refunded",
      value: fmt(summary.totalRefunded),
      hint: `${summary.refundCount} succeeded refund transaction${summary.refundCount === 1 ? "" : "s"}`,
      accent: summary.totalRefunded > 0 ? "warning" : "neutral",
    },
    {
      label: "Unpaid Booked Value",
      value: fmt(summary.unpaidBookedAmount),
      hint: `${summary.bookedAppointmentCount} active booking${summary.bookedAppointmentCount === 1 ? "" : "s"} · Pending payments: ${fmt(summary.pendingPaymentAmount)}`,
      accent: summary.unpaidBookedAmount > 0 ? "warning" : "neutral",
    },
  ]
}

const ACCENT_BORDER_CLASSES: Record<NonNullable<MetricCardItem["accent"]>, string> = {
  primary: "border-l-4 border-l-primary",
  success: "border-l-4 border-l-success",
  warning: "border-l-4 border-l-warning",
  neutral: "border-l-4 border-l-outline-variant",
}

function RevenueAnalyticsTab({ data, loading = false }: RevenueAnalyticsTabProps) {
  const methodColumns: DataTableColumn<PaymentMethodBreakdownItem>[] = [
    {
      id: "method",
      header: "Payment Method",
      accessorKey: "paymentMethod",
      sortable: true,
      cell: (row) => (
        <span className="font-medium text-on-surface">{row.paymentMethod}</span>
      ),
    },
    {
      id: "currency",
      header: "Currency",
      accessorKey: "currency",
      sortable: true,
      cell: (row) => <Badge variant="default">{row.currency}</Badge>,
    },
    {
      id: "count",
      header: "Transactions",
      accessorKey: "succeededCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface">{row.succeededCount}</span>
      ),
    },
    {
      id: "amount",
      header: "Settled Total",
      accessorKey: "succeededAmount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="font-semibold tabular-nums text-on-surface">
          {formatCurrency(row.succeededAmount, { currency: row.currency })}
        </span>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      <Alert variant="info" title="Settled Payment Accounting">
        Revenue totals include only <strong>Succeeded</strong> payments and{" "}
        <strong>Succeeded</strong> refunds grouped strictly per currency.{" "}
        Pending and failed payment attempts are tracked separately and never
        inflated into collected revenue.
      </Alert>

      {data.currencies.map((summary) => {
        const cards = buildCurrencyCards(summary)
        return (
          <section key={summary.currency} className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <h2 className="text-base font-semibold text-on-surface">
                  Currency Summary
                </h2>
                <Badge variant="info">{summary.currency}</Badge>
              </div>
              {summary.failedPaymentAmount > 0 && (
                <span className="text-xs text-on-surface-variant">
                  Failed attempts excluded:{" "}
                  <strong className="text-error">
                    {formatCurrency(summary.failedPaymentAmount, {
                      currency: summary.currency,
                    })}
                  </strong>
                </span>
              )}
            </div>

            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
              {cards.map((card) => (
                <Card
                  key={card.label}
                  padding="md"
                  className={ACCENT_BORDER_CLASSES[card.accent ?? "neutral"]}
                >
                  <p className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                    {card.label}
                  </p>
                  <p className="mt-2 text-2xl font-bold tabular-nums text-on-surface">
                    {card.value}
                  </p>
                  <p className="mt-2 text-xs text-on-surface-variant">{card.hint}</p>
                </Card>
              ))}
            </div>
          </section>
        )
      })}

      <Card padding="md">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="text-base font-semibold text-on-surface">
              Recorded Payment Methods
            </h3>
            <p className="text-xs text-on-surface-variant">
              Offline/manual collection breakdown across cash, card terminal, and
              bank transfers.
            </p>
          </div>
          <Badge variant="default">
            {data.paymentMethods.length} method{data.paymentMethods.length === 1 ? "" : "s"}
          </Badge>
        </div>

        {data.paymentMethods.length === 0 ? (
          <EmptyState
            title="No succeeded payments in this period"
            description="Adjust the date range or record a payment on an appointment to see payment method breakdowns."
          />
        ) : (
          <DataTable
            columns={methodColumns}
            data={data.paymentMethods}
            getRowKey={(row) => `${row.currency}-${row.paymentMethod}`}
            loading={loading}
            ariaLabel="Recorded payment methods breakdown"
          />
        )}
      </Card>
    </div>
  )
}

export default RevenueAnalyticsTab
