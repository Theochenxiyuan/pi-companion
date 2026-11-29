import { readFileSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const chatSrcDir = resolve(dirname(fileURLToPath(import.meta.url)), '..')

function expandCssImports(filePath: string): string {
  const content = readFileSync(filePath, 'utf8')
  const baseDir = dirname(filePath)
  return content.replace(/@import\s+['"]([^'"]+)['"]\s*;/gu, (_, target: string) =>
    expandCssImports(resolve(baseDir, target)),
  )
}

export function readGlobalStyles(): string {
  return expandCssImports(resolve(chatSrcDir, 'styles.css'))
}

export function globalStyleFiles(): string[] {
  const entryPath = resolve(chatSrcDir, 'styles.css')
  const content = readFileSync(entryPath, 'utf8')
  const baseDir = dirname(entryPath)
  const imported = [...content.matchAll(/@import\s+['"]([^'"]+)['"]\s*;/gu)]
    .map(match => resolve(baseDir, match[1]!))
  return imported.length > 0 ? [entryPath, ...imported] : [entryPath]
}
