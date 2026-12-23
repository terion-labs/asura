import type { UseCaseSlug } from '~/i18n/types'

export interface UseCaseComparison {
  before: string
  after: string
}

export type UseCaseExample = {
  id: string
  label: string
  title: string
  scenario: string
  points: string[]
} & ({ shot: string; alt: string } | { animation: 'continuity' })

export interface UseCase {
  slug: UseCaseSlug
  /** Short title for nav dropdown and cards. */
  label: string
  /** Context shown in the navigation menu. */
  audience: string
  /** Crisp one-liner describing the real-world job. */
  summary: string
  pageTitle: string
  description: string
  hero: {
    headline: string
    emphasis: string
    lede: string
    shot: string
    alt: string
  }
  comparisons: UseCaseComparison[]
  examples: UseCaseExample[]
  faqs: { q: string; a: string }[]
}

interface UseCaseStructure {
  slug: UseCaseSlug
  heroShot: string
  examples: ReadonlyArray<
    | { id: string; shot: string }
    | { id: string; animation: 'continuity' }
  >
}

export const useCaseStructures: readonly UseCaseStructure[] = [
  {
    slug: 'remote-servers',
    heroShot: 'workspace-terminals.webp',
    examples: [
      { id: 'localhost', shot: 'workspace-browser-remote.webp' },
      { id: 'continuity', animation: 'continuity' },
      { id: 'processes', shot: 'workspace-process-monitor.webp' },
    ],
  },
  {
    slug: 'devops',
    heroShot: 'workspace-kubernetes-logs.webp',
    examples: [
      { id: 'helm', shot: 'workspace-kubernetes-helm.webp' },
      { id: 'docker', shot: 'workspace-docker-logs.webp' },
      { id: 'approval', shot: 'workspace-kubernetes-agent.webp' },
    ],
  },
  {
    slug: 'client-work',
    heroShot: 'settings-workspace-editor-networking.webp',
    examples: [
      { id: 'vpn', shot: 'settings-networking.webp' },
      { id: 'isolation', shot: 'settings-workspace-editor-isolated.webp' },
      { id: 'switching', shot: 'settings-workspaces.webp' },
    ],
  },
  {
    slug: 'full-stack',
    heroShot: 'workspace-terminals.webp',
    examples: [
      { id: 'sql', shot: 'workspace-database.webp' },
      { id: 'redis', shot: 'workspace-redis.webp' },
      { id: 'git', shot: 'workspace-git.webp' },
    ],
  },
  {
    slug: 'ai-agent',
    heroShot: 'workspace-agent-approval.webp',
    examples: [
      { id: 'approval', shot: 'workspace-kubernetes-agent.webp' },
      { id: 'takeover', shot: 'workspace-agent.webp' },
      { id: 'models', shot: 'settings-sheet-ai-provider.webp' },
      { id: 'cli', shot: 'workspace-cli-list.webp' },
    ],
  },
]

export function useLocalizedUseCases() {
  const { m, fmt, localizedFacts } = useI18n()

  const useCases = computed<UseCase[]>(() => {
    const facts = localizedFacts.value
    const params = {
      databases: facts.databases.join(', '),
      fileProviders: facts.fileProviders.join(', '),
      networkRoutes: facts.networkRoutes.join(', '),
      providers: facts.providers.join(', '),
    }

    return useCaseStructures.map((structure) => {
      const copy = m.value.useCases[structure.slug]
      const exampleMap = copy.examples as Record<
        string,
        { label: string; title: string; scenario: string; points: string[]; alt?: string }
      >
      return {
        slug: structure.slug,
        label: copy.label,
        audience: copy.audience,
        summary: copy.summary,
        pageTitle: copy.pageTitle,
        description: copy.description,
        hero: {
          headline: copy.hero.headline,
          emphasis: copy.hero.emphasis,
          lede: copy.hero.lede,
          shot: structure.heroShot,
          alt: copy.hero.alt,
        },
        comparisons: copy.comparisons,
        examples: structure.examples.map((ex) => {
          const exCopy = exampleMap[ex.id]!
          const base = {
            id: ex.id,
            label: exCopy.label,
            title: exCopy.title,
            scenario: exCopy.scenario,
            points: exCopy.points.map(point => fmt(point, params)),
          }
          if ('animation' in ex) {
            return { ...base, animation: ex.animation }
          }
          return { ...base, shot: ex.shot, alt: exCopy.alt ?? '' }
        }),
        faqs: copy.faqs.map(faq => ({ q: faq.q, a: fmt(faq.a, params) })),
      }
    })
  })

  function findUseCase(slug: string): UseCase | undefined {
    return useCases.value.find(item => item.slug === slug)
  }

  return { useCases, findUseCase }
}
