<script setup lang="ts">
import { computed, onBeforeUnmount, reactive, ref, watch } from 'vue'
import {
  api,
  errorMessage,
  type FeedItemRef,
  type FilterNode,
  type MessageTemplate,
  type RoutePreview,
  type RoutePreviewItem,
} from '../api'
import { timeAgo } from '../format'
import DiscordChannelPicker from './DiscordChannelPicker.vue'
import DiscordMessagePreview from './DiscordMessagePreview.vue'

/**
 * Runs the newest items of the feed through the route's unsaved filter and template on the server and shows the chosen
 * item as a Discord message. Refreshes a moment after the filter or template change.
 */
const props = defineProps<{
  feedId: number
  filter: FilterNode | null
  template: MessageTemplate | null
  /** Parameters of the route's first Discord destination, to preselect the channel for sending. */
  channel: Record<string, string> | null
  canSend: boolean
}>()

const counts = [5, 10, 25]
const count = ref(5)
const preview = ref<RoutePreview | null>(null)
const error = ref<string | null>(null)
const loading = ref(false)
const selectedId = ref<string | null>(null)
const sending = ref(false)
const target = reactive<Record<string, string>>({})

const selected = computed(() => preview.value?.items.find((item) => item.id === selectedId.value) ?? null)
const itemRef = computed<FeedItemRef | null>(() => (selected.value ? { feedId: props.feedId, itemId: selected.value.id } : null))
const templateBroken = computed(() => (preview.value?.templateErrors.length ?? 0) > 0)
const filterBroken = computed(() => (preview.value?.filterErrors.length ?? 0) > 0)

let sequence = 0
async function load(refresh = false) {
  const current = ++sequence
  loading.value = true
  try {
    const result = await api.previewRoute({
      feedId: props.feedId,
      filter: props.filter,
      template: props.template,
      count: count.value,
      refresh,
    })
    if (current !== sequence) {
      return
    }
    preview.value = result
    error.value = null
    if (!result.items.some((item) => item.id === selectedId.value)) {
      selectedId.value = (result.items.find((item) => item.passes && !item.tooOld) ?? result.items[0])?.id ?? null
    }
  } catch (e) {
    if (current === sequence) {
      error.value = errorMessage(e)
    }
  } finally {
    if (current === sequence) {
      loading.value = false
    }
  }
}

function verdict(item: RoutePreviewItem): { label: string; css: string } {
  if (item.passes === true) {
    return { label: 'Passes', css: 'ok' }
  }
  if (item.passes === false) {
    return { label: 'Filtered out', css: 'bad' }
  }
  return { label: item.filterError ? 'Filter error' : 'Filter invalid', css: 'warn' }
}

function openSend() {
  if (!sending.value) {
    for (const key of Object.keys(target)) {
      delete target[key]
    }
    Object.assign(target, props.channel ?? {})
  }
  sending.value = !sending.value
}

let timer: ReturnType<typeof setTimeout> | undefined
watch(
  () => JSON.stringify([props.filter, props.template]),
  () => {
    clearTimeout(timer)
    timer = setTimeout(() => load(), 500)
  },
)
watch(count, () => load())
onBeforeUnmount(() => clearTimeout(timer))
load()
</script>

<template>
  <div class="stack">
    <div class="row spread">
      <h2 style="margin: 0">Preview</h2>
      <div class="row">
        <span v-if="preview" class="muted">Items read {{ timeAgo(preview.fetchedAt) }}</span>
        <select v-model.number="count" style="width: auto" aria-label="Number of items">
          <option v-for="n in counts" :key="n" :value="n">{{ n }} items</option>
        </select>
        <button class="small" type="button" :disabled="loading" @click="load(true)">{{ loading ? 'Loading...' : 'Reload feed' }}</button>
      </div>
    </div>
    <p v-if="error" class="notice error">{{ error }}</p>
    <p v-else-if="!preview" class="muted">Reading the feed...</p>
    <template v-if="preview">
      <p v-if="preview.items.length === 0" class="muted">The feed has no items right now.</p>
      <p v-if="filterBroken" class="notice">The filter has problems, so no item gets a verdict until they are fixed.</p>
      <ul v-if="preview.items.length > 0" class="plain preview-items" aria-label="Feed items">
        <li v-for="item in preview.items" :key="item.id">
          <button
            type="button"
            class="preview-item"
            :class="{ selected: item.id === selectedId }"
            :aria-pressed="item.id === selectedId"
            @click="selectedId = item.id"
          >
            <span class="truncate preview-title">{{ item.title || item.link || item.id }}</span>
            <span class="row preview-meta">
              <span class="muted">{{ item.published ? timeAgo(item.published) : 'no date' }}</span>
              <span class="badge" :class="verdict(item).css">{{ verdict(item).label }}</span>
              <span v-if="item.tooOld" class="badge warn" title="Older than the maximum item age; the scheduler skips it">Too old</span>
            </span>
          </button>
        </li>
      </ul>
      <div v-if="selected" class="stack">
        <p v-if="selected.filterError" class="notice">{{ selected.filterError }}</p>
        <p v-if="selected.passes === false" class="muted">This item does not pass the filter, so the route would not send it.</p>
        <p v-if="templateBroken" class="notice">Fix the template problems to see the message.</p>
        <p v-else-if="selected.renderError" class="notice error">The template failed on this item: {{ selected.renderError }}</p>
        <DiscordMessagePreview v-if="selected.message" :message="selected.message" />
        <p v-if="selected.link" class="muted truncate">
          Original: <a :href="selected.link" target="_blank" rel="noopener noreferrer">{{ selected.link }}</a>
        </p>
        <div v-if="canSend" class="stack">
          <div>
            <button class="small" type="button" :disabled="templateBroken" @click="openSend">
              {{ sending ? 'Hide sending' : 'Send this message to a Discord channel...' }}
            </button>
          </div>
          <DiscordChannelPicker v-if="sending" :parameters="target" :template="template" :item="itemRef" />
        </div>
      </div>
    </template>
  </div>
</template>

<style scoped>
.preview-items {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
}

.preview-item {
  display: flex;
  width: 100%;
  align-items: center;
  justify-content: space-between;
  gap: 0.25rem 0.75rem;
  flex-wrap: wrap;
  text-align: left;
  background: var(--bg);
}

.preview-item.selected {
  border-color: var(--accent);
  box-shadow: inset 3px 0 0 var(--accent);
}

.preview-title {
  flex: 1 1 14rem;
}

.preview-meta {
  flex: none;
  gap: 0.35rem;
}
</style>
