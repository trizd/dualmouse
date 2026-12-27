import { defineConfig } from "cf/config";

export default defineConfig({
  worker: {
    name: "dualmouse-site",
    compatibilityDate: "2026-12-26",
    assets: {
      notFoundHandling: "404-page",
    },
  },
});
