<script setup lang="ts">
import { computed } from 'vue'
import type { RenderedMessage } from '../api'
import { renderMarkdown } from '../markdown'

/** Shows a rendered message the way Discord's dark theme draws it: bot header, Markdown text and the embed. */
const props = withDefaults(defineProps<{ message: RenderedMessage; botName?: string; avatarUrl?: string; sentAt?: Date }>(), {
  botName: 'InformadoRSS',
  avatarUrl: '/logo.png',
  sentAt: () => new Date(),
})

const embed = computed(() => props.message.embed)
const content = computed(() => (props.message.content ? renderMarkdown(props.message.content) : ''))
const title = computed(() => (embed.value?.title ? renderMarkdown(embed.value.title, { blocks: false, links: false }) : ''))
const description = computed(() => (embed.value?.description ? renderMarkdown(embed.value.description) : ''))
const color = computed(() =>
  embed.value?.color === null || embed.value?.color === undefined ? '#1e1f22' : `#${embed.value.color.toString(16).padStart(6, '0')}`,
)
const fields = computed(() =>
  (embed.value?.fields ?? []).map((field) => ({
    ...field,
    nameHtml: renderMarkdown(field.name, { blocks: false, links: false }),
    valueHtml: renderMarkdown(field.value),
  })),
)

const time = new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit' })
const day = new Intl.DateTimeFormat(undefined, { dateStyle: 'short' })

function discordTime(date: Date): string {
  const today = new Date()
  const yesterday = new Date(today)
  yesterday.setDate(today.getDate() - 1)
  if (date.toDateString() === today.toDateString()) {
    return `Today at ${time.format(date)}`
  }
  if (date.toDateString() === yesterday.toDateString()) {
    return `Yesterday at ${time.format(date)}`
  }
  return `${day.format(date)} ${time.format(date)}`
}

const timestamp = computed(() => (embed.value?.timestamp ? discordTime(new Date(embed.value.timestamp)) : ''))
</script>

<template>
  <div class="discord">
    <img class="discord-avatar" :src="avatarUrl" alt="" />
    <div class="discord-body">
      <div class="discord-header">
        <span class="discord-name">{{ botName }}</span>
        <span class="discord-tag">APP</span>
        <span class="discord-time">{{ discordTime(sentAt) }}</span>
      </div>
      <div v-if="content" class="discord-markdown" v-html="content"></div>
      <article v-if="embed" class="discord-embed" :style="{ borderLeftColor: color }">
        <div class="discord-embed-top">
          <div class="discord-embed-main">
            <div v-if="embed.author" class="discord-embed-author">{{ embed.author }}</div>
            <div v-if="title" class="discord-embed-title">
              <a v-if="embed.url" :href="embed.url" target="_blank" rel="noopener noreferrer" v-html="title"></a>
              <span v-else v-html="title"></span>
            </div>
            <div v-if="description" class="discord-markdown discord-embed-description" v-html="description"></div>
            <div v-if="fields.length > 0" class="discord-embed-fields">
              <div v-for="(field, index) in fields" :key="index" class="discord-embed-field" :class="{ inline: field.inline }">
                <div class="discord-embed-field-name" v-html="field.nameHtml"></div>
                <div class="discord-markdown" v-html="field.valueHtml"></div>
              </div>
            </div>
          </div>
          <img
            v-if="embed.thumbnailUrl"
            class="discord-embed-thumbnail"
            :src="embed.thumbnailUrl"
            alt=""
            loading="lazy"
            referrerpolicy="no-referrer"
          />
        </div>
        <img v-if="embed.imageUrl" class="discord-embed-image" :src="embed.imageUrl" alt="" loading="lazy" referrerpolicy="no-referrer" />
        <div v-if="embed.footer || timestamp" class="discord-embed-footer">
          <span v-if="embed.footer">{{ embed.footer }}</span>
          <span v-if="embed.footer && timestamp"> &bull; </span>
          <span v-if="timestamp">{{ timestamp }}</span>
        </div>
      </article>
    </div>
  </div>
</template>

<style scoped>
.discord {
  --discord-bg: #313338;
  --discord-embed-bg: #2b2d31;
  --discord-text: #dbdee1;
  --discord-strong: #f2f3f5;
  --discord-muted: #949ba4;
  --discord-link: #00a8fc;
  --discord-code-bg: #1e1f22;
  display: flex;
  gap: 1rem;
  padding: 0.75rem 1rem;
  background: var(--discord-bg);
  color: var(--discord-text);
  border-radius: var(--radius);
  font-family: 'gg sans', 'Noto Sans', 'Helvetica Neue', Helvetica, Arial, sans-serif;
  font-size: 1rem;
  line-height: 1.375;
  overflow-wrap: anywhere;
  color-scheme: dark;
}

.discord-avatar {
  width: 2.5rem;
  height: 2.5rem;
  border-radius: 50%;
  flex: none;
}

.discord-body {
  flex: 1;
  min-width: 0;
}

.discord-header {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.25rem 0.4rem;
}

.discord-name {
  color: var(--discord-strong);
  font-weight: 500;
}

.discord-tag {
  background: #5865f2;
  color: #fff;
  font-size: 0.625rem;
  font-weight: 600;
  padding: 0 0.275rem;
  border-radius: 0.1875rem;
  line-height: 0.9375rem;
}

.discord-time {
  color: var(--discord-muted);
  font-size: 0.75rem;
}

.discord-markdown {
  white-space: normal;
}

.discord-markdown :deep(a),
.discord-embed :deep(a) {
  color: var(--discord-link);
  text-decoration: none;
}

.discord-markdown :deep(a:hover) {
  text-decoration: underline;
}

.discord-markdown :deep(strong) {
  font-weight: 700;
}

.discord-markdown :deep(h1),
.discord-markdown :deep(h2),
.discord-markdown :deep(h3) {
  color: var(--discord-strong);
  margin: 0.5rem 0 0.25rem;
  line-height: 1.375;
}

.discord-markdown :deep(h1) {
  font-size: 1.5rem;
}

.discord-markdown :deep(h2) {
  font-size: 1.25rem;
}

.discord-markdown :deep(h3) {
  font-size: 1rem;
}

.discord-markdown :deep(code) {
  background: var(--discord-code-bg);
  border-radius: 0.25rem;
  padding: 0 0.2em;
  font-size: 0.875em;
}

.discord-markdown :deep(pre) {
  background: var(--discord-embed-bg);
  border: 1px solid var(--discord-code-bg);
  border-radius: 0.25rem;
  padding: 0.5em;
  margin: 0.25rem 0;
  white-space: pre-wrap;
  max-width: 100%;
}

.discord-markdown :deep(pre code) {
  background: none;
  padding: 0;
}

.discord-markdown :deep(blockquote) {
  margin: 0;
  padding: 0 0.5rem 0 0.75rem;
  border-left: 4px solid #4e5058;
}

.discord-markdown :deep(ul),
.discord-markdown :deep(ol) {
  margin: 0.25rem 0;
  padding-left: 1.5rem;
}

.discord-markdown :deep(.md-subtext) {
  display: block;
  color: var(--discord-muted);
  font-size: 0.8125rem;
}

.discord-markdown :deep(.spoiler) {
  background: #1e1f22;
  border-radius: 0.25rem;
  padding: 0 0.15em;
}

.discord-embed {
  margin-top: 0.25rem;
  max-width: 32.5rem;
  padding: 0.5rem 1rem 1rem 0.75rem;
  background: var(--discord-embed-bg);
  border-left: 4px solid;
  border-radius: 0.25rem;
}

.discord-embed-top {
  display: flex;
  gap: 1rem;
}

.discord-embed-main {
  flex: 1;
  min-width: 0;
}

.discord-embed-main > * {
  margin-top: 0.5rem;
}

.discord-embed-author {
  color: var(--discord-strong);
  font-size: 0.875rem;
  font-weight: 600;
}

.discord-embed-title {
  color: var(--discord-strong);
  font-weight: 600;
}

.discord-embed-description {
  font-size: 0.875rem;
}

.discord-embed-fields {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  font-size: 0.875rem;
}

.discord-embed-field {
  flex: 1 1 100%;
}

.discord-embed-field.inline {
  flex: 1 1 9rem;
}

.discord-embed-field-name {
  color: var(--discord-strong);
  font-weight: 600;
  margin-bottom: 0.125rem;
}

.discord-embed-thumbnail {
  flex: none;
  width: 5rem;
  height: 5rem;
  object-fit: contain;
  object-position: top;
  border-radius: 0.25rem;
  margin-top: 0.5rem;
}

.discord-embed-image {
  display: block;
  max-width: 100%;
  max-height: 18.75rem;
  border-radius: 0.25rem;
  margin-top: 1rem;
}

.discord-embed-footer {
  color: var(--discord-muted);
  font-size: 0.75rem;
  margin-top: 0.5rem;
}

@media (max-width: 30rem) {
  .discord {
    gap: 0.6rem;
    padding: 0.6rem;
  }

  .discord-avatar {
    width: 2rem;
    height: 2rem;
  }

  .discord-embed-thumbnail {
    width: 3.5rem;
    height: 3.5rem;
  }
}
</style>
