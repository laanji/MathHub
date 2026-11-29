import { defineConfig } from "vite";
export default defineConfig({
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      "/api": { target: "https://localhost:5081", secure: false },
      "/health": { target: "https://localhost:5081", secure: false },
    },
  },
  build: { sourcemap: false },
});
