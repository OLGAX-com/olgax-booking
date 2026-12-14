import { RouterProvider } from "react-router-dom"
import { AuthProvider } from "./contexts/AuthContext"
import { WorkspaceProvider } from "./contexts/WorkspaceContext"
import { router } from "./routes/router"

function App() {
  return (
    <AuthProvider>
      <WorkspaceProvider>
        <RouterProvider router={router} />
      </WorkspaceProvider>
    </AuthProvider>
  )
}

export default App
