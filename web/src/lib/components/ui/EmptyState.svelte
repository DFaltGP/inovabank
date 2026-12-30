<script lang="ts">
	import type { Snippet } from 'svelte';
	import Icon from '@iconify/svelte';
	import {
		resolveEmptyStateIllustration,
		type EmptyStateIllustrationId
	} from './emptyStateIllustrations';

	interface Props {
		title: string;
		description?: string;
		icon?: string;
		illustrationId?: EmptyStateIllustrationId;
		imageSrc?: string;
		darkImageSrc?: string;
		imageAlt?: string;
		compact?: boolean;
		actions?: Snippet;
		class?: string;
	}

	let {
		title,
		description,
		icon,
		illustrationId,
		imageSrc,
		darkImageSrc,
		imageAlt = '',
		compact = false,
		actions,
		class: className = ''
	}: Props = $props();

	const illustration = $derived(
		resolveEmptyStateIllustration(illustrationId, imageSrc, darkImageSrc)
	);
</script>

{#if compact}
	<div class="mx-auto flex w-full max-w-sm flex-col items-center justify-center px-4 py-10 text-center {className}">
		{#if illustration.light}
			<div
				class="mb-4 flex aspect-[16/10] w-full max-w-[240px] items-center justify-center"
				data-illustration-id={illustration.id ?? undefined}
			>
				<img
					src={illustration.light.src}
					alt={imageAlt}
					class="h-full w-full object-contain dark:hidden {illustration.light.className}"
					loading="lazy"
				/>
				{#if illustration.dark}
					<img
						src={illustration.dark.src}
						alt={imageAlt}
						class="hidden h-full w-full object-contain dark:block {illustration.dark.className}"
						loading="lazy"
					/>
				{/if}
			</div>
		{:else if icon}
			<div
				class="mb-4 flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--text-muted)]"
				aria-hidden="true"
			>
				<Icon {icon} class="h-6 w-6" />
			</div>
		{/if}

		<h2 class="text-sm font-semibold tracking-tight text-[var(--text)]">{title}</h2>
		{#if description}
			<p class="mt-1 text-xs leading-relaxed text-[var(--text-muted)]">{description}</p>
		{/if}
		{#if actions}
			<div class="mt-4 flex flex-wrap items-center justify-center gap-2">
				{@render actions()}
			</div>
		{/if}
	</div>
{:else}
	<div
		class="mx-auto flex min-h-[calc(100vh-11rem)] w-full max-w-2xl flex-col items-center justify-center py-6 {className}"
	>
		{#if illustration.light}
			<div
				class="flex aspect-[16/10] w-full items-center justify-center"
				data-illustration-id={illustration.id ?? undefined}
			>
				<img
					src={illustration.light.src}
					alt={imageAlt}
					class="h-full w-full max-w-[420px] object-contain dark:hidden {illustration.light.className}"
					loading="lazy"
				/>
				{#if illustration.dark}
					<img
						src={illustration.dark.src}
						alt={imageAlt}
						class="hidden h-full w-full max-w-[420px] object-contain dark:block {illustration.dark.className}"
						loading="lazy"
					/>
				{/if}
			</div>
		{:else if icon}
			<div
				class="flex aspect-[16/10] w-full items-center justify-center text-[var(--text-muted)]"
				aria-hidden="true"
			>
				<Icon {icon} class="h-16 w-16" />
			</div>
		{/if}

		<div class="mt-6 flex w-full flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
			<div class="min-w-0 text-left">
				<h2 class="text-xl font-bold tracking-tight text-[var(--text)] sm:text-2xl">
					{title}
				</h2>
				{#if description}
					<p class="mt-1 text-sm leading-relaxed text-[var(--text-muted)]">
						{description}
					</p>
				{/if}
			</div>

			{#if actions}
				<div class="flex shrink-0 flex-wrap items-center gap-2.5 sm:justify-end">
					{@render actions()}
				</div>
			{/if}
		</div>
	</div>
{/if}
