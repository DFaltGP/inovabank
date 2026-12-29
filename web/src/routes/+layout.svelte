<script lang="ts">
	import '../app.css';
	import type { Snippet } from 'svelte';
	import { onMount } from 'svelte';
	import { page } from '$app/state';
	import {
		ArrowLeftRight,
		Building2,
		Eye,
		EyeOff,
		FileText,
		Home,
		Menu,
		Moon,
		Settings,
		Sun,
		UserPlus,
		X
	} from 'lucide-svelte';
	import { accountStore } from '$lib/state/account.svelte';
	import { Badge } from '$lib/components/ui';
	import { normalizeAccountStatus } from '$lib/types/api';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();
	let mobileMenuOpen = $state(false);

	const navItems = [
		{ href: '/', label: 'Início', icon: Home },
		{ href: '/onboarding', label: 'Abrir Conta', icon: UserPlus },
		{ href: '/statement', label: 'Extrato', icon: FileText },
		{ href: '/transactions', label: 'Movimentações', icon: ArrowLeftRight },
		{ href: '/settings', label: 'Configurações', icon: Settings }
	] as const;

	onMount(() => {
		accountStore.init();
	});

	function isActive(href: string): boolean {
		const pathname = page.url.pathname;
		if (href === '/') return pathname === '/';
		return pathname === href || pathname.startsWith(`${href}/`);
	}

	function formatShortId(id: string): string {
		return id.length > 10 ? `${id.slice(0, 8)}…` : id;
	}

	const accountStatus = $derived(
		accountStore.account ? normalizeAccountStatus(accountStore.account.status) : null
	);

	const statusVariant = $derived(
		accountStatus === 'Ativa'
			? 'success'
			: accountStatus === 'Bloqueada'
				? 'warning'
				: 'neutral'
	);

	function closeMobileMenu(): void {
		mobileMenuOpen = false;
	}
</script>

<div class="min-h-screen bg-[var(--bg)] text-[var(--text)]">
	<!-- Mobile backdrop -->
	{#if mobileMenuOpen}
		<button
			type="button"
			class="fixed inset-0 z-40 bg-black/50 lg:hidden"
			aria-label="Fechar menu de navegação"
			onclick={closeMobileMenu}
		></button>
	{/if}

	<!-- Sidebar -->
	<aside
		class="fixed inset-y-0 left-0 z-50 flex w-64 flex-col bg-[var(--graphite-950)] text-zinc-100 transition-transform duration-200 lg:translate-x-0 {mobileMenuOpen
			? 'translate-x-0'
			: '-translate-x-full'}"
	>
		<!-- Brand -->
		<div class="flex h-16 items-center justify-between border-b border-[var(--graphite-800)] px-5">
			<a href="/" class="flex items-center gap-2.5" onclick={closeMobileMenu}>
				<span
					class="flex h-8 w-8 items-center justify-center rounded-lg bg-[var(--brand)] text-[var(--brand-contrast)] font-bold text-sm"
					aria-hidden="true"
				>
					IB
				</span>
				<div class="leading-tight">
					<span class="block text-sm font-semibold tracking-tight text-white">
						InovaBank <span class="text-[var(--brand)]">PJ</span>
					</span>
					<span class="block text-[11px] text-zinc-400">Conta Empresarial</span>
				</div>
			</a>

			<button
				type="button"
				class="rounded-md p-1.5 text-zinc-400 hover:bg-[var(--graphite-800)] hover:text-white lg:hidden"
				aria-label="Fechar menu"
				onclick={closeMobileMenu}
			>
				<X class="h-5 w-5" />
			</button>
		</div>

		<!-- Navigation -->
		<nav aria-label="Navegação principal" class="flex-1 overflow-y-auto px-3 py-5">
			<ul class="flex flex-col gap-1">
				{#each navItems as item}
					{@const active = isActive(item.href)}
					{@const Icon = item.icon}
					<li>
						<a
							href={item.href}
							onclick={closeMobileMenu}
							aria-current={active ? 'page' : undefined}
							class="flex items-center gap-3 rounded-[var(--radius-sm)] px-3 py-2.5 text-sm font-medium transition-colors {active
								? 'bg-[var(--graphite-800)] text-white'
								: 'text-zinc-400 hover:bg-[var(--graphite-900)] hover:text-zinc-100'}"
						>
							<Icon
								class="h-4 w-4 shrink-0 {active ? 'text-[var(--brand)]' : 'text-zinc-500'}"
							/>
							<span>{item.label}</span>
						</a>
					</li>
				{/each}
			</ul>
		</nav>

		<!-- Active account footer -->
		<div class="border-t border-[var(--graphite-800)] p-4">
			{#if accountStore.account}
				<div class="flex items-start gap-2.5 rounded-[var(--radius-sm)] bg-[var(--graphite-900)] p-3">
					<Building2 class="mt-0.5 h-4 w-4 shrink-0 text-[var(--brand)]" />
					<div class="min-w-0 flex-1">
						<p class="truncate text-xs font-medium text-white">
							{accountStore.account.razaoSocial}
						</p>
						<p class="truncate text-[11px] text-zinc-400">
							Ag. {accountStore.account.agencia}
						</p>
					</div>
				</div>
			{:else if accountStore.accountId}
				<div class="flex items-center gap-2.5 rounded-[var(--radius-sm)] bg-[var(--graphite-900)] p-3">
					<Building2 class="h-4 w-4 shrink-0 text-[var(--brand)]" />
					<div class="min-w-0">
						<p class="text-[11px] text-zinc-400">Conta selecionada</p>
						<p class="truncate text-xs font-medium text-white">
							{formatShortId(accountStore.accountId)}
						</p>
					</div>
				</div>
			{:else}
				<a
					href="/onboarding"
					onclick={closeMobileMenu}
					class="block rounded-[var(--radius-sm)] border border-[var(--graphite-700)] bg-[var(--graphite-900)] px-3 py-2.5 text-center text-xs font-medium text-zinc-200 transition-colors hover:border-[var(--brand)] hover:text-white"
				>
					Abrir conta PJ
				</a>
			{/if}
		</div>
	</aside>

	<!-- Main column -->
	<div class="flex min-h-screen flex-col lg:pl-64">
		<!-- Topbar -->
		<header
			class="sticky top-0 z-30 flex h-16 items-center justify-between gap-4 border-b border-[var(--border)] bg-[var(--surface)]/95 px-4 backdrop-blur sm:px-6 lg:px-8"
		>
			<div class="flex items-center gap-3 min-w-0">
				<button
					type="button"
					class="inline-flex h-9 w-9 items-center justify-center rounded-[var(--radius-sm)] border border-[var(--border)] text-[var(--text)] hover:bg-[var(--surface-muted)] lg:hidden"
					aria-label="Abrir menu de navegação"
					onclick={() => (mobileMenuOpen = true)}
				>
					<Menu class="h-5 w-5" />
				</button>

				<div class="flex items-center gap-2.5 min-w-0">
					{#if accountStore.account}
						<span class="truncate text-sm font-medium text-[var(--text)]">
							{accountStore.account.razaoSocial}
						</span>
						{#if accountStatus}
							<Badge variant={statusVariant} class="hidden sm:inline-flex">
								{accountStatus}
							</Badge>
						{/if}
					{:else if accountStore.accountId}
						<span class="truncate text-sm text-[var(--text-muted)]">
							Conta {formatShortId(accountStore.accountId)}
						</span>
					{:else}
						<span class="text-sm text-[var(--text-muted)]">Nenhuma conta selecionada</span>
					{/if}
				</div>
			</div>

			<div class="flex items-center gap-2 shrink-0">
				<button
					type="button"
					onclick={() => accountStore.toggleHideBalance()}
					aria-label={accountStore.hideBalance ? 'Mostrar saldos' : 'Ocultar saldos'}
					title={accountStore.hideBalance ? 'Mostrar saldos' : 'Ocultar saldos'}
					class="inline-flex h-9 items-center gap-1.5 rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 text-xs font-medium text-[var(--text-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
				>
					{#if accountStore.hideBalance}
						<Eye class="h-4 w-4" />
						<span class="hidden sm:inline">Mostrar saldo</span>
					{:else}
						<EyeOff class="h-4 w-4" />
						<span class="hidden sm:inline">Ocultar saldo</span>
					{/if}
				</button>

				<button
					type="button"
					onclick={() => accountStore.toggleTheme()}
					aria-label={accountStore.theme === 'dark' ? 'Ativar tema claro' : 'Ativar tema escuro'}
					title={accountStore.theme === 'dark' ? 'Ativar tema claro' : 'Ativar tema escuro'}
					class="inline-flex h-9 w-9 items-center justify-center rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] text-[var(--text-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
				>
					{#if accountStore.theme === 'dark'}
						<Sun class="h-4 w-4" />
					{:else}
						<Moon class="h-4 w-4" />
					{/if}
				</button>
			</div>
		</header>

		<!-- Content -->
		<main class="flex-1 px-4 py-6 sm:px-6 lg:px-8">
			<div class="mx-auto w-full max-w-6xl">
				{@render children()}
			</div>
		</main>
	</div>
</div>
