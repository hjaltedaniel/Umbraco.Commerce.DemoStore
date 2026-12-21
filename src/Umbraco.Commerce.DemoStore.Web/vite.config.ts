import { defineConfig } from 'vite'
import solid from 'vite-plugin-solid'

export default defineConfig({
    plugins: [solid()],
    base: '/islands/',
    build: {
        outDir: 'wwwroot/islands',
        rollupOptions: {
            input: 'Client/shop.ts',
            output: {
                entryFileNames: 'shop.js',
                assetFileNames: asset => asset.names[0]?.endsWith('.css') ? 'shop.css' : '[name]-[hash][extname]'
            }
        }
    }
})
