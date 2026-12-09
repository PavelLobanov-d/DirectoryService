import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  async rewrites() {
    const fileServiceUrl =
      process.env.FILE_SERVICE_BASE_URL ?? "http://localhost:8081";
    const backendUrl =
      process.env.BACKEND_BASE_URL ?? "http://localhost:8080/api";

    return [
      {
        source: "/api/:path*",
        destination: `${backendUrl}/:path*`,
      },
      {
        source: "/file-service/:path*",
        destination: `${fileServiceUrl}/:path*`,
      },
    ];
  },
  /* config options here */
  output: "standalone",
  devIndicators: false,
  experimental: {
    agentFeedback: true,
  },
  cacheComponents: true,
  partialPrefetching: true,
  reactCompiler: true,
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
