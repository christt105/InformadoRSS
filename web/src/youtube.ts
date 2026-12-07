import type { FilterCondition, FilterGroup, FilterNode } from './api'

export const shortsExclusion: FilterCondition = { type: 'condition', negate: true, field: 'link', operator: 'contains', value: '/shorts/' }

const channelId = /^UC[0-9A-Za-z_-]{22}$/

/** True for `https://www.youtube.com/feeds/videos.xml?channel_id=UC...`, the feed of a channel (playlist feeds are not). */
export function isYouTubeChannelFeed(feedUrl: string): boolean {
  try {
    const url = new URL(feedUrl)
    const host = url.hostname.toLowerCase()
    return (
      (host === 'youtube.com' || host.endsWith('.youtube.com')) &&
      url.pathname === '/feeds/videos.xml' &&
      channelId.test(url.searchParams.get('channel_id') ?? '')
    )
  } catch {
    return false
  }
}

/** True when the pasted text looks like a YouTube handle or URL, so it is worth resolving instead of fetching as a feed. */
export function looksLikeYouTubeInput(text: string): boolean {
  const value = text.trim()
  if (!value || /\s/.test(value)) {
    return false
  }
  if (value.startsWith('@') || channelId.test(value)) {
    return value.length > 1
  }
  try {
    const url = new URL(value.includes('://') ? value : `https://${value}`)
    const host = url.hostname.toLowerCase()
    if (host === 'youtu.be') {
      return true
    }
    if (host === 'youtube.com' || host.endsWith('.youtube.com')) {
      return url.pathname !== '/feeds/videos.xml' && url.pathname.length > 1
    }
  } catch {
    return false
  }
  return false
}

function isShortsExclusion(node: FilterNode): boolean {
  return (
    node.type === 'condition' &&
    node.negate === true &&
    node.field === 'link' &&
    node.operator === 'contains' &&
    node.value === shortsExclusion.value
  )
}

/** True when the filter requires every item's link to not contain `/shorts/`: an AND group with the condition as a direct child. */
export function hasShortsExclusion(root: FilterGroup): boolean {
  return root.type === 'all' && !root.negate && root.children.some(isShortsExclusion)
}

function clone<T>(node: T): T {
  return JSON.parse(JSON.stringify(node)) as T
}

function replaceRoot(root: FilterGroup, next: FilterGroup) {
  for (const key of Object.keys(root)) {
    delete (root as unknown as Record<string, unknown>)[key]
  }
  Object.assign(root, next)
}

/**
 * Adds or removes the Shorts exclusion in place, ANDed with whatever the filter already holds. Returns whether the filter
 * still has any condition afterwards, so the caller can fall back to "send every item".
 */
export function setShortsExclusion(root: FilterGroup, exclude: boolean, hasFilter: boolean): boolean {
  if (exclude) {
    if (!hasFilter || root.children.length === 0) {
      replaceRoot(root, { type: 'all', children: [{ ...shortsExclusion }] })
    } else if (root.type === 'all' && !root.negate) {
      if (!root.children.some(isShortsExclusion)) {
        root.children.push({ ...shortsExclusion })
      }
    } else {
      replaceRoot(root, { type: 'all', children: [{ ...shortsExclusion }, clone(root)] })
    }
    return true
  }

  if (root.type === 'all' && !root.negate) {
    root.children = root.children.filter((child) => !isShortsExclusion(child))
    const only = root.children.length === 1 ? root.children[0] : null
    if (only && only.type !== 'condition') {
      replaceRoot(root, clone(only))
    }
  }
  return root.children.length > 0
}
