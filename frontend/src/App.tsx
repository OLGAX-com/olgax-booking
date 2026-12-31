import { LazyMotion, MotionConfig, domAnimation, domMax } from "motion/react"
import { RouterProvider } from "react-router-dom"
import { AuthProvider } from "./contexts/AuthContext"
import { WorkspaceProvider } from "./contexts/WorkspaceContext"
import { router } from "./routes/router"

function App() {
  return (
    <MotionConfig reducedMotion="user">
      {/* The development showcase also renders the workspace layout animations. */}
      <LazyMotion features={import.meta.env.DEV ? domMax : domAnimation} strict>
        <AuthProvider>
          <WorkspaceProvider>
            <RouterProvider router={router} />
          </WorkspaceProvider>
        </AuthProvider>
      </LazyMotion>
    </MotionConfig>
  )
}

export default App
