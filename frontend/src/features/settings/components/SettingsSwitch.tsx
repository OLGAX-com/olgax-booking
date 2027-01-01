import type { ChangeEventHandler } from "react"

interface SettingsSwitchProps {
  name: string
  label: string
  helperText?: string
  checked: boolean
  disabled?: boolean
  onChange: ChangeEventHandler<HTMLInputElement>
}

export default function SettingsSwitch({
  name, label, helperText, checked, disabled, onChange,
}: SettingsSwitchProps) {
  return (
    <label className={`flex items-center gap-3 ${disabled ? "cursor-default" : "cursor-pointer"} ${helperText ? "w-full justify-between" : ""}`}>
      <span className="min-w-0">
        <span className="block text-sm font-semibold text-on-surface">{label}</span>
        {helperText && <span className="mt-1 block text-xs leading-relaxed text-on-surface-variant">{helperText}</span>}
      </span>
      <input
        className="peer sr-only"
        type="checkbox"
        role="switch"
        aria-label={label}
        name={name}
        checked={checked}
        disabled={disabled}
        onChange={onChange}
      />
      <span
        aria-hidden="true"
        className="h-6 w-11 shrink-0 rounded-full bg-outline-variant p-1 transition-colors after:block after:size-4 after:rounded-full after:bg-white after:shadow-sm after:transition-transform peer-checked:bg-primary peer-checked:after:translate-x-5 peer-focus-visible:ring-2 peer-focus-visible:ring-primary peer-focus-visible:ring-offset-2 peer-disabled:opacity-50 motion-reduce:after:transition-none"
      />
    </label>
  )
}
