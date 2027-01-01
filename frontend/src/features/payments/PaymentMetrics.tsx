import MetricStrip from "../../components/ui/MetricStrip"
import { formatMoney } from "../../lib/format"
import collected from "./assets/collected.svg?no-inline"
import pending from "./assets/pending.svg?no-inline"
import successful from "./assets/successful.svg?no-inline"
import type { PaymentItem } from "./paymentsApi"

function sumByCurrency(items: PaymentItem[]) {
  const totals = new Map<string, number>()
  for (const { amount: { amount, currency } } of items) {
    totals.set(currency, (totals.get(currency) ?? 0) + amount)
  }
  return Array.from(totals, ([currency, amount]) => formatMoney({ amount, currency })).join(" · ") || "—"
}

export default function PaymentMetrics({ items }: { items: PaymentItem[] }) {
  const paid = items.filter(item => item.paymentStatus === "succeeded")
  const waiting = items.filter(item => item.paymentStatus === "pending")
  return (
    <section aria-label="Transactions on this page" className="space-y-2">
      <p className="text-xs font-semibold uppercase tracking-wide text-on-surface-variant">On this page</p>
      <MetricStrip metrics={[
        { label: "Gross payments", value: sumByCurrency(paid), hint: "Before refunds", icon: collected },
        { label: "Pending payments", value: sumByCurrency(waiting), hint: `${waiting.length} pending`, icon: pending },
        { label: "Successful transactions", value: paid.length, hint: `Out of ${items.length} transactions`, icon: successful },
      ]} />
    </section>
  )
}
