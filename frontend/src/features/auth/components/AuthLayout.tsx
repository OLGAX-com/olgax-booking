import type { ReactNode } from "react"
import { Link } from "react-router-dom"
import { FadeIn } from "../../../components/motion"
import Card from "../../../components/ui/Card"
import brand from "../assets/brand.svg"
import calendar from "../assets/calendar.svg"
import signIn from "../assets/signin.svg"

interface AuthLayoutProps {
  registration?: boolean
  invitation?: boolean
  verification?: boolean
  children: ReactNode
}

function Brand({ registration = false }) {
  return (
    <div className="flex items-center gap-3 font-semibold tracking-tight text-white">
      <span className={`grid size-10 place-items-center rounded-card shadow-sm ${registration ? "bg-primary-container" : "bg-white"}`}>
        <img src={registration ? calendar : brand} alt="" />
      </span>
      <div>
        <p className="text-xl">Olgax Book</p>
        {registration && <p className="text-[11px] font-medium tracking-widest text-primary-border">WORKSPACE PLATFORM</p>}
      </div>
    </div>
  )
}

function AuthFooter() {
  return <footer className="text-center text-xs text-slate-500">Powered by <strong className="font-semibold text-primary">Olgax Book</strong></footer>
}

export default function AuthLayout({
  registration = false,
  invitation = false,
  verification = false,
  children,
}: AuthLayoutProps) {
  return (
    <main className="grid min-h-dvh grid-rows-[auto_1fr] bg-slate-50 lg:grid-cols-2 lg:grid-rows-1">
      <aside className="flex flex-col justify-between gap-12 bg-[#0b4444] bg-[radial-gradient(ellipse_at_bottom_right,#0f766e88,transparent_42%),radial-gradient(ellipse_at_top_left,#0f766e66,transparent_45%)] px-6 py-5 lg:p-12 xl:p-16">
        <Brand registration={registration} />
        <FadeIn className={`hidden max-w-lg lg:block ${registration ? "mb-auto" : ""}`}>
          <p className="text-4xl font-bold leading-tight tracking-tight text-white">
            {verification ? <>Verify your email<br />address.</> : invitation ? <>Join your team’s<br />workspace.</> : registration ? <>Start organizing your<br />business.</> : <>Your business,<br />beautifully organized.</>}
          </p>
          <p className="mt-4 max-w-md leading-relaxed text-teal-50/85">
            {verification
              ? "Confirming your email keeps your account secure and ensures you receive booking notifications and updates."
              : invitation
              ? "Accept your invitation to collaborate on bookings, staff schedules, and customer appointments."
              : registration
              ? "Create your workspace and bring appointments, staff, and customer management together in one place."
              : "Manage appointments, staff, services, and schedules from one simple workspace."}
          </p>
        </FadeIn>
        <p className="hidden text-xs text-primary-border lg:block">
          {registration ? "One workspace. Better business management." : "Appointment & Business Management"}
        </p>
      </aside>
      <section className="flex min-w-0 flex-col items-center justify-between gap-8 px-4 py-8 sm:px-8 xl:px-14">
        <FadeIn className="my-auto w-full max-w-lg">
          <Card variant="elevated" padding="none" className="rounded-panel border border-slate-200 p-5 sm:p-8">
            {registration && (
              <p className="mb-6 border-b border-slate-200 pb-5 text-sm text-slate-600">
                Already have an account?{" "}
                <Link className="inline-flex items-center gap-1 font-semibold text-primary hover:underline" to="/login">
                  Sign in <img alt="" src={signIn} />
                </Link>
              </p>
            )}
            {!invitation && !verification && (
              <>
                <h1 className="text-2xl font-bold tracking-tight">{registration ? "Create your account" : "Welcome back"}</h1>
                <p className="mb-6 mt-1 text-sm leading-relaxed text-slate-600">
                  {registration ? "Get started with Olgax Book. Set up your account before creating or joining a workspace." : "Sign in to your Olgax Book account."}
                </p>
              </>
            )}
            {children}
          </Card>
        </FadeIn>
        <AuthFooter />
      </section>
    </main>
  )
}
