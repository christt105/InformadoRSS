/**
 * A small renderer for the Markdown subset Discord shows in messages and embeds. It escapes all text first and only emits
 * its own tags, and links only to http(s) URLs, so the result is safe for `v-html`.
 */

export interface MarkdownOptions {
  /** Block syntax (headers, quotes, lists, subtext, code blocks); off for one-line fields such as embed titles. */
  blocks?: boolean
  /** Masked and bare links; Discord ignores them in embed titles. */
  links?: boolean
}

const escapes: Record<string, string> = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }

export function escapeHtml(text: string): string {
  return text.replace(/[&<>"']/g, (c) => escapes[c])
}

function isWebUrl(text: string): boolean {
  try {
    const url = new URL(text)
    return url.protocol === 'https:' || url.protocol === 'http:'
  } catch {
    return false
  }
}

function link(url: string, label: string): string {
  return `<a href="${escapeHtml(url)}" target="_blank" rel="noopener noreferrer">${label}</a>`
}

interface Rule {
  pattern: RegExp
  render: (match: RegExpExecArray, options: Required<MarkdownOptions>) => string | null
  /** Only applies where a word starts, like Discord's `_italic_`. */
  wordStart?: boolean
}

const wrap = (tag: string, cls?: string) => (match: RegExpExecArray, options: Required<MarkdownOptions>) =>
  `<${tag}${cls ? ` class="${cls}"` : ''}>${inline(match[1], options)}</${tag}>`

const rules: Rule[] = [
  { pattern: /^\\([^A-Za-z0-9\s])/, render: (m) => escapeHtml(m[1]) },
  { pattern: /^(`+)([\s\S]*?[^`])\1(?!`)/, render: (m) => `<code>${escapeHtml(m[2].trim() || m[2])}</code>` },
  {
    pattern: /^\[([^\][]+)\]\(<?(https?:\/\/[^\s<>()]+(?:\([^\s<>()]*\)[^\s<>()]*)*)>?(?:\s+"[^"]*")?\)/,
    render: (m, o) => (o.links && isWebUrl(m[2]) ? link(m[2], inline(m[1], { ...o, links: false })) : null),
  },
  { pattern: /^<(https?:\/\/[^\s>]+)>/, render: (m, o) => (o.links && isWebUrl(m[1]) ? link(m[1], escapeHtml(m[1])) : null) },
  {
    pattern: /^https?:\/\/[^\s<]+[^\s<.,:;"')\]!?*_~|]/,
    render: (m, o) => (o.links && isWebUrl(m[0]) ? link(m[0], escapeHtml(m[0])) : null),
  },
  { pattern: /^\*\*\*([\s\S]+?)\*\*\*(?!\*)/, render: (m, o) => `<strong><em>${inline(m[1], o)}</em></strong>` },
  { pattern: /^\*\*([\s\S]+?)\*\*(?!\*)/, render: wrap('strong') },
  { pattern: /^__([\s\S]+?)__(?!_)/, render: wrap('u') },
  { pattern: /^\*(?=\S)([\s\S]*?\S)\*(?!\*)/, render: wrap('em') },
  { pattern: /^_([\s\S]+?)_(?![A-Za-z0-9_])/, render: wrap('em'), wordStart: true },
  { pattern: /^~~([\s\S]+?)~~/, render: wrap('s') },
  { pattern: /^\|\|([\s\S]+?)\|\|/, render: wrap('span', 'spoiler') },
]

const plain = /^[\s\S]+?(?=[\\`[<*_~|]|https?:\/\/|$)/

function inline(text: string, options: Required<MarkdownOptions>): string {
  let html = ''
  let rest = text
  let previous = ''
  while (rest.length > 0) {
    let done = false
    for (const rule of rules) {
      if (rule.wordStart && /[A-Za-z0-9]/.test(previous)) {
        continue
      }
      const match = rule.pattern.exec(rest)
      if (!match) {
        continue
      }
      const rendered = rule.render(match, options)
      if (rendered === null) {
        continue
      }
      html += rendered
      previous = match[0].slice(-1)
      rest = rest.slice(match[0].length)
      done = true
      break
    }
    if (done) {
      continue
    }
    const match = plain.exec(rest)
    const chunk = match && match[0].length > 0 ? match[0] : rest[0]
    html += escapeHtml(chunk).replace(/\n/g, '<br>')
    previous = chunk.slice(-1)
    rest = rest.slice(chunk.length)
  }
  return html
}

function blocks(text: string, options: Required<MarkdownOptions>): string {
  const lines = text.split('\n')
  const out: string[] = []
  let paragraph: string[] = []
  const flush = () => {
    if (paragraph.length > 0) {
      out.push(`<span class="md-text">${inline(paragraph.join('\n'), options)}</span>`)
      paragraph = []
    }
  }

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i]
    if (line.startsWith('```')) {
      const rest = [line.slice(3), ...lines.slice(i + 1)].join('\n')
      const close = rest.indexOf('```')
      if (close >= 0) {
        flush()
        let code = rest.slice(0, close)
        const newline = code.indexOf('\n')
        if (newline >= 0 && /^[A-Za-z0-9_+.-]*$/.test(code.slice(0, newline).trim())) {
          code = code.slice(newline + 1)
        }
        out.push(`<pre><code>${escapeHtml(code.replace(/\n$/, ''))}</code></pre>`)
        const consumed = rest.slice(0, close + 3)
        i += consumed.split('\n').length - 1
        const tail = rest.slice(close + 3).split('\n')[0]
        if (tail.trim()) {
          paragraph.push(tail)
        }
        continue
      }
    }

    const header = /^(#{1,3}) +(\S.*)$/.exec(line)
    if (header) {
      flush()
      const level = header[1].length
      out.push(`<h${level}>${inline(header[2], options)}</h${level}>`)
      continue
    }

    const subtext = /^-# +(\S.*)$/.exec(line)
    if (subtext) {
      flush()
      out.push(`<small class="md-subtext">${inline(subtext[1], options)}</small>`)
      continue
    }

    if (/^>>> /.test(line)) {
      flush()
      out.push(`<blockquote>${blocks([line.slice(4), ...lines.slice(i + 1)].join('\n'), options)}</blockquote>`)
      break
    }

    if (/^> ?/.test(line) && line !== '>') {
      flush()
      const quoted: string[] = []
      while (i < lines.length && /^> ?/.test(lines[i])) {
        quoted.push(lines[i].replace(/^> ?/, ''))
        i++
      }
      i--
      out.push(`<blockquote>${blocks(quoted.join('\n'), options)}</blockquote>`)
      continue
    }

    const item = /^( *)[-*] +(\S.*)$/.exec(line)
    if (item) {
      flush()
      const entries: string[] = []
      while (i < lines.length) {
        const entry = /^( *)[-*] +(\S.*)$/.exec(lines[i])
        if (!entry) {
          break
        }
        entries.push(`<li>${inline(entry[2], options)}</li>`)
        i++
      }
      i--
      out.push(`<ul>${entries.join('')}</ul>`)
      continue
    }

    const numbered = /^(\d{1,9})[.)] +(\S.*)$/.exec(line)
    if (numbered) {
      flush()
      const entries: string[] = []
      while (i < lines.length) {
        const entry = /^\d{1,9}[.)] +(\S.*)$/.exec(lines[i])
        if (!entry) {
          break
        }
        entries.push(`<li>${inline(entry[1], options)}</li>`)
        i++
      }
      i--
      out.push(`<ol start="${Number(numbered[1])}">${entries.join('')}</ol>`)
      continue
    }

    paragraph.push(line)
  }
  flush()
  return out.join('')
}

/** Renders Discord Markdown to HTML. */
export function renderMarkdown(text: string, options: MarkdownOptions = {}): string {
  const resolved: Required<MarkdownOptions> = { blocks: options.blocks ?? true, links: options.links ?? true }
  return resolved.blocks ? blocks(text, resolved) : inline(text, resolved)
}
