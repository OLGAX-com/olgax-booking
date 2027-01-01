export default function PaymentChoices<T extends string>({
  label, name, value, options, disabled, error, onSelect,
}: {
  label: string
  name: string
  value: T
  options: { label: string; value: T }[]
  disabled: boolean
  error?: string
  onSelect: (value: T) => void
}) {
  return (
    <fieldset disabled={disabled} className="min-w-0">
      <legend className="mb-2 text-sm font-medium">{label}</legend>
      <div className="grid grid-cols-3 gap-1.5">
        {options.map(option => (
          <label key={option.value} className="flex">
            <input
              type="radio"
              className="peer sr-only"
              name={name}
              value={option.value}
              checked={option.value === value}
              onChange={() => onSelect(option.value)}
              required
            />
            <span className="grid min-h-10 w-full cursor-pointer place-items-center rounded-control border border-outline-variant px-1 text-center text-xs font-medium [overflow-wrap:anywhere] transition-colors peer-checked:border-primary peer-checked:bg-primary-soft peer-checked:text-primary peer-focus-visible:ring-2 peer-focus-visible:ring-primary peer-focus-visible:ring-offset-2 peer-disabled:opacity-60 sm:text-sm">
              {option.label}
            </span>
          </label>
        ))}
      </div>
      {error && <p role="alert" className="mt-1 text-xs text-error">{error}</p>}
    </fieldset>
  )
}
