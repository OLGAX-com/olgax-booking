import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

export default defineConfig({
  plugins: [
    react(),
    tailwindcss(),
  ],
  build: {
    rolldownOptions: {
      output: {
        codeSplitting: {
          // Group App's static dependencies without pulling in lazy routes.
          groups: [{ name: 'app', test: /\/src\/App\.tsx$/ }],
        },
      },
    },
  },
})
