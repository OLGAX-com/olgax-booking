import { useState, type ComponentProps } from "react"
import Input from "../../../components/ui/Input"
import lock from "../assets/lock.svg"
import password from "../assets/password.svg"
import confirm from "../assets/confirm.svg"
import eye from "../assets/eye.svg"
import visible from "../assets/visible.svg"

export default function PasswordInput(props: Omit<ComponentProps<typeof Input>, "type">) {
  const [revealed, setRevealed] = useState(false)
  const isNew = props.autoComplete === "new-password"
  const icon = props.name === "confirmPassword" ? confirm : isNew ? password : lock
  return (
    <Input
      {...props}
      type={revealed ? "text" : "password"}
      leadingIcon={<img src={icon} alt="" />}
      trailingAction={
        <button type="button" disabled={props.disabled}
          aria-label={`${revealed ? "Hide" : "Show"} ${props.label?.toLowerCase() ?? "password"}`}
          className="relative grid size-11 place-items-center rounded-control focus-visible:ring-2 focus-visible:ring-primary"
          onClick={() => setRevealed(value => !value)}>
          <img src={isNew ? visible : eye} alt="" />
          {revealed && <span aria-hidden="true" className="absolute h-px w-5 rotate-45 bg-slate-600" />}
        </button>
      }
    />
  )
}
