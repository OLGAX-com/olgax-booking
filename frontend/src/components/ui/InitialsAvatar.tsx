export default function InitialsAvatar({ name, tile = false }: { name: string; tile?: boolean }) {
  const initials = name.trim().split(/\s+/).slice(0, 2).map(word => Array.from(word)[0]).join("").toUpperCase()
  return (
    <span aria-hidden="true" className={`grid shrink-0 place-items-center font-semibold ${tile
      ? "size-12 rounded-card bg-primary text-white"
      : "size-10 rounded-full bg-primary-soft text-sm text-primary"}`}>
      {initials || "?"}
    </span>
  )
}
