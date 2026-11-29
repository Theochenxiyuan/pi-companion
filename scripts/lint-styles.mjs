import { readdirSync, readFileSync } from 'node:fs'
import { dirname, join, relative, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const scriptDirectory = dirname(fileURLToPath(import.meta.url))
const repositoryRoot = resolve(scriptDirectory, '..')
const chatSourceRoot = resolve(repositoryRoot, 'src/PiCompanion.Chat/src')

const generatedFiles = new Set([
  'color-tokens.css',
  'typography.css',
  'component-tokens.css',
])

function collectStyleSources(directory, output = []) {
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const fullPath = join(directory, entry.name)
    if (entry.isDirectory()) {
      collectStyleSources(fullPath, output)
      continue
    }

    if (entry.name.endsWith('.css') && !generatedFiles.has(entry.name)) {
      output.push({ path: fullPath, content: readFileSync(fullPath, 'utf8'), lineOffset: 0 })
      continue
    }

    if (entry.name.endsWith('.vue')) {
      const source = readFileSync(fullPath, 'utf8')
      for (const match of source.matchAll(/<style\b[^>]*>([\s\S]*?)<\/style>/gu)) {
        const prefix = source.slice(0, match.index ?? 0)
        const lineOffset = prefix.split(/\r?\n/u).length - 1
        output.push({ path: fullPath, content: match[1] ?? '', lineOffset })
      }
    }
  }
  return output
}

function stripCssComments(css) {
  return css.replace(/\/\*[\s\S]*?\*\//gu, comment => comment.replace(/[^\n]/gu, ' '))
}

function topLevelSpacingPxViolations(value) {
  let depth = 0
  let buffer = ''
  const bad = []
  const flush = () => {
    for (const match of buffer.matchAll(/(?<![a-zA-Z0-9_-])(-?\d+(?:\.\d+)?)px\b/gu)) {
      const numeric = Math.abs(Number(match[1]))
      if (numeric > 2) {
        bad.push(match[0])
      }
    }
    buffer = ''
  }
  for (let index = 0; index < value.length; index++) {
    const ch = value[index]
    if (ch === '(') {
      if (depth === 0) flush()
      depth++
    } else if (ch === ')') {
      depth = Math.max(0, depth - 1)
    } else if (depth === 0) {
      buffer += ch
    }
  }
  flush()
  return bad
}

const files = collectStyleSources(chatSourceRoot)
const violations = []

for (const file of files) {
  const rel = relative(repositoryRoot, file.path).replaceAll('\\', '/')
  const cleaned = stripCssComments(file.content)
  const lines = cleaned.split(/\r?\n/u)
  let inReducedMotion = false
  let reducedMotionDepth = 0

  lines.forEach((rawLine, index) => {
    const lineNo = file.lineOffset + index + 1
    const line = rawLine.trim()
    const opens = (rawLine.match(/\{/gu) ?? []).length
    const closes = (rawLine.match(/\}/gu) ?? []).length

    if (line.includes('prefers-reduced-motion')) {
      inReducedMotion = true
      reducedMotionDepth = 0
    }
    if (inReducedMotion) {
      reducedMotionDepth += opens - closes
    }

    // 1. Raw color literals
    if (/#[\da-f]{3,8}\b/iu.test(line) || /\b(?:rgba?|hsla?)\s*\(/iu.test(line)) {
      violations.push(`${rel}:${lineNo}: color-literal — use semantic color tokens instead of literal colors`)
    }

    // 2. Direct raw tone references
    if (/--color-tone-\d+/u.test(line)) {
      violations.push(`${rel}:${lineNo}: semantic-color — replace raw --color-tone-N with a semantic color role`)
    }

    // 3. border-radius must use --radius-* token, 0, 50%, or inherit
    for (const match of line.matchAll(/border(?:-[a-z]+)?-radius\s*:\s*([^;}\n]+)/giu)) {
      const value = match[1].trim()
      if (!/^(?:var\(--radius-[a-z0-9-]+\)|0|50%|inherit)(?:\s+(?:var\(--radius-[a-z0-9-]+\)|0|50%|inherit))*$/u.test(value)) {
        violations.push(`${rel}:${lineNo}: border-radius-token — "${value}" must use var(--radius-*), 0, 50%, or inherit`)
      }
    }

    // 4. z-index must use --z-index-* token or local 0/1/2/auto
    for (const match of line.matchAll(/z-index\s*:\s*([^;}\n]+)/giu)) {
      const value = match[1].trim()
      if (!/^(?:var\(--z-index-[a-z0-9-]+\)|[012]|auto)$/u.test(value)) {
        violations.push(`${rel}:${lineNo}: z-index-token — "${value}" must use var(--z-index-*) or local 0/1/2`)
      }
    }

    // 5. transition / transition-duration must use motion tokens (except reduced-motion 0.01ms)
    if (!inReducedMotion) {
      for (const match of line.matchAll(/transition(?:-duration)?\s*:\s*([^;}\n]+)/giu)) {
        const value = match[1].trim()
        if (/\b\d+(?:\.\d+)?m?s\b/u.test(value)) {
          violations.push(`${rel}:${lineNo}: transition-duration-token — "${value}" must use var(--motion-duration-*)`)
        }
      }
    }

    // 6. Spacing properties must use --space-* tokens (allow 0, auto, 1px/2px hairlines, calc/clamp)
    for (const match of line.matchAll(/(?:^|[;{\s])((?:margin|padding|gap|row-gap|column-gap)(?:-[a-z]+)?)\s*:\s*([^;}\n]+)/giu)) {
      const prop = match[1]
      const value = match[2].trim()
      const badPx = topLevelSpacingPxViolations(value)
      if (badPx.length > 0) {
        violations.push(`${rel}:${lineNo}: spacing-token — ${prop} contains off-token px value(s): ${badPx.join(', ')}`)
      }
    }

    // 7. !important allowlist (reduced-motion + global resize drag cursor)
    if (line.includes('!important') && !inReducedMotion && !line.includes('body.sidebar-resizing')) {
      violations.push(`${rel}:${lineNo}: no-important — avoid !important outside reduced-motion or drag-resize overrides`)
    }

    // 8. outline: 0 / outline: none (allowlist .ui-menu-content:focus in ui-components.css)
    if (/outline\s*:\s*(?:0|none)\b/iu.test(line) && !rel.endsWith('ui-components.css')) {
      violations.push(`${rel}:${lineNo}: focus-outline — do not suppress focus outline with outline: 0/none`)
    }

    // 9. Unconditional filter / not-allowed cursor
    if (/(?<!backdrop-)filter\s*:/iu.test(line)) {
      violations.push(`${rel}:${lineNo}: no-raw-filter — replace filter with theme-aware semantic colors`)
    }
    if (/cursor\s*:\s*not-allowed\b/iu.test(line)) {
      violations.push(`${rel}:${lineNo}: disabled-cursor — use cursor: default for disabled controls`)
    }

    // 10. Selector specificity: disallow ID selectors except #app
    if (line.includes('{')) {
      const selector = line.split('{')[0]
      if (/#(?!app\b)[a-zA-Z_-]/u.test(selector)) {
        violations.push(`${rel}:${lineNo}: selector-max-specificity — avoid ID selector "${selector.trim()}"`)
      }
    }

    if (inReducedMotion && reducedMotionDepth <= 0 && closes > 0) {
      inReducedMotion = false
    }
  })
}

if (violations.length > 0) {
  console.error(`Style lint failed with ${violations.length} violation(s):`)
  for (const item of violations) {
    console.error(`  ${item}`)
  }
  process.exitCode = 1
} else {
  console.log(`Style lint passed across ${files.length} style source(s) (0 violations).`)
}
