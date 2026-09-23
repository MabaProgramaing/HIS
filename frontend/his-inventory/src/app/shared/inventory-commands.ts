import { CommandPaletteConfig, PaletteCommand } from '@greenland/his-shared';

/**
 * What the palette (HIS-063) offers in inventory besides search: the workflows a storekeeper starts
 * many times a day, and the screens worth a jump. Labels come from the app catalog (`palette.cmd.*`);
 * a permission keeps a command out of a palette whose owner could not act on it.
 */
export const INVENTORY_COMMANDS: PaletteCommand[] = [
  { id: 'procurement-wizard', label: 'Procurement wizard', labelKey: 'palette.cmd.procurementWizard', icon: 'pi-compass', route: '/procurement/wizard', keywords: ['rfq', 'quote', 'source', 'tender'], permission: 'inventory:rfqs:write' },
  { id: 'new-purchase-order', label: 'New purchase order', labelKey: 'palette.cmd.newPurchaseOrder', icon: 'pi-shopping-cart', route: '/purchase-orders/new', keywords: ['po', 'buy', 'order'], permission: 'inventory:purchase-orders:write' },
  { id: 'new-item', label: 'New item', labelKey: 'palette.cmd.newItem', icon: 'pi-box', route: '/items/new', keywords: ['product', 'sku'], permission: 'inventory:items:write' },
  { id: 'post-issue', label: 'Post an issue', labelKey: 'palette.cmd.postIssue', icon: 'pi-sign-out', route: '/issues/new', keywords: ['consume', 'issue', 'dispense'], permission: 'inventory:ledger:write' },
  { id: 'new-adjustment', label: 'New stock adjustment', labelKey: 'palette.cmd.newAdjustment', icon: 'pi-sliders-h', route: '/adjustments/new', keywords: ['adjust', 'correction'], permission: 'inventory:ledger:write' },
  { id: 'start-cycle-count', label: 'Start a cycle count', labelKey: 'palette.cmd.startCycleCount', icon: 'pi-list-check', route: '/cycle-counts/new', keywords: ['count', 'stocktake'] },
  { id: 'new-transfer', label: 'New warehouse transfer', labelKey: 'palette.cmd.newTransfer', icon: 'pi-arrows-h', route: '/warehouse-transfers/new', keywords: ['move', 'transfer'] },
  { id: 'new-requisition', label: 'New requisition', labelKey: 'palette.cmd.newRequisition', icon: 'pi-file-edit', route: '/requisitions/new', keywords: ['request'] },
  { id: 'receive-goods', label: 'Receive goods', labelKey: 'palette.cmd.receiveGoods', icon: 'pi-inbox', route: '/purchase-orders', keywords: ['grn', 'receipt', 'delivery'], permission: 'inventory:goods-receipts:write' },
  { id: 'go-dashboard', label: 'Go to dashboard', labelKey: 'palette.cmd.goDashboard', icon: 'pi-home', route: '/dashboard' },
  { id: 'go-shortages', label: 'Go to warehouse shortages', labelKey: 'palette.cmd.goShortages', icon: 'pi-exclamation-triangle', route: '/warehouse-shortages', keywords: ['stock-out', 'reorder'] },
  { id: 'go-expiring', label: 'Go to expiring stock', labelKey: 'palette.cmd.goExpiring', icon: 'pi-clock', route: '/expiring-stock', keywords: ['expiry', 'lots'] },
  { id: 'go-recalls', label: 'Go to recalls', labelKey: 'palette.cmd.goRecalls', icon: 'pi-megaphone', route: '/recalls' },
  { id: 'go-replenishment', label: 'Go to replenishment', labelKey: 'palette.cmd.goReplenishment', icon: 'pi-refresh', route: '/replenishment', keywords: ['cover', 'reorder'] },
  { id: 'go-scan', label: 'Scan a barcode', labelKey: 'palette.cmd.goScan', icon: 'pi-qrcode', route: '/barcodes', keywords: ['gs1', 'gtin', 'barcode'] },
];

export const INVENTORY_PALETTE: CommandPaletteConfig = {
  module: 'inventory',
  basePath: '/inventory',
  commands: INVENTORY_COMMANDS,
};
