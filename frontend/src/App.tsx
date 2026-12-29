import { LazyMotion, MotionConfig, domMax } from "motion/react"
import { RouterProvider } from "react-router-dom"
import { AuthProvider } from "./contexts/AuthContext"
import { WorkspaceProvider } from "./contexts/WorkspaceContext"
import { router } from "./routes/router"

function App() {
  return (
    <MotionConfig reducedMotion="user">
      <LazyMotion features={domMax} strict>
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
