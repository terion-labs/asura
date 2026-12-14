import type en from './messages/en.json'

export type SiteMessages = typeof en
export type UseCaseSlug = keyof SiteMessages['useCases']
export type PanelId = keyof SiteMessages['panelTour']['panels']
