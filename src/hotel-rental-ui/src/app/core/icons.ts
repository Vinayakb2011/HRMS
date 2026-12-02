import { Injectable, inject } from '@angular/core';
import { MatIconRegistry } from '@angular/material/icon';
import { DomSanitizer } from '@angular/platform-browser';
import account_balance from '@material-symbols/svg-400/outlined/account_balance.svg';
import add from '@material-symbols/svg-400/outlined/add.svg';
import alternate_email from '@material-symbols/svg-400/outlined/alternate_email.svg';
import apartment from '@material-symbols/svg-400/outlined/apartment.svg';
import arrow_back from '@material-symbols/svg-400/outlined/arrow_back.svg';
import bolt from '@material-symbols/svg-400/outlined/bolt.svg';
import calendar_month from '@material-symbols/svg-400/outlined/calendar_month.svg';
import cancel from '@material-symbols/svg-400/outlined/cancel.svg';
import check_circle from '@material-symbols/svg-400/outlined/check_circle.svg';
import chevron_right from '@material-symbols/svg-400/outlined/chevron_right.svg';
import close from '@material-symbols/svg-400/outlined/close.svg';
import contract from '@material-symbols/svg-400/outlined/contract.svg';
import dark_mode from '@material-symbols/svg-400/outlined/dark_mode.svg';
import dashboard from '@material-symbols/svg-400/outlined/dashboard.svg';
import download from '@material-symbols/svg-400/outlined/download.svg';
import edit_note from '@material-symbols/svg-400/outlined/edit_note.svg';
import error from '@material-symbols/svg-400/outlined/error.svg';
import fact_check from '@material-symbols/svg-400/outlined/fact_check.svg';
import filter_alt_off from '@material-symbols/svg-400/outlined/filter_alt_off.svg';
import history from '@material-symbols/svg-400/outlined/history.svg';
import inbox from '@material-symbols/svg-400/outlined/inbox.svg';
import light_mode from '@material-symbols/svg-400/outlined/light_mode.svg';
import lock_reset from '@material-symbols/svg-400/outlined/lock_reset.svg';
import logout from '@material-symbols/svg-400/outlined/logout.svg';
import mail from '@material-symbols/svg-400/outlined/mail.svg';
import manage_accounts from '@material-symbols/svg-400/outlined/manage_accounts.svg';
import mark_email_unread from '@material-symbols/svg-400/outlined/mark_email_unread.svg';
import menu from '@material-symbols/svg-400/outlined/menu.svg';
import more_vert from '@material-symbols/svg-400/outlined/more_vert.svg';
import outgoing_mail from '@material-symbols/svg-400/outlined/outgoing_mail.svg';
import payments from '@material-symbols/svg-400/outlined/payments.svg';
import pending_actions from '@material-symbols/svg-400/outlined/pending_actions.svg';
import picture_as_pdf from '@material-symbols/svg-400/outlined/picture_as_pdf.svg';
import pin from '@material-symbols/svg-400/outlined/pin.svg';
import play_circle from '@material-symbols/svg-400/outlined/play_circle.svg';
import receipt_long from '@material-symbols/svg-400/outlined/receipt_long.svg';
import refresh from '@material-symbols/svg-400/outlined/refresh.svg';
import request_quote from '@material-symbols/svg-400/outlined/request_quote.svg';
import schedule from '@material-symbols/svg-400/outlined/schedule.svg';
import schedule_send from '@material-symbols/svg-400/outlined/schedule_send.svg';
import search from '@material-symbols/svg-400/outlined/search.svg';
import sell from '@material-symbols/svg-400/outlined/sell.svg';
import send from '@material-symbols/svg-400/outlined/send.svg';
import storefront from '@material-symbols/svg-400/outlined/storefront.svg';
import tune from '@material-symbols/svg-400/outlined/tune.svg';
import upload from '@material-symbols/svg-400/outlined/upload.svg';
import visibility from '@material-symbols/svg-400/outlined/visibility.svg';
import warning from '@material-symbols/svg-400/outlined/warning.svg';
import account_balance_wallet from '@material-symbols/svg-400/outlined/account_balance_wallet.svg';
import bar_chart from '@material-symbols/svg-400/outlined/bar_chart.svg';
import chevron_left from '@material-symbols/svg-400/outlined/chevron_left.svg';
import csv from '@material-symbols/svg-400/outlined/csv.svg';
import description from '@material-symbols/svg-400/outlined/description.svg';
import domain from '@material-symbols/svg-400/outlined/domain.svg';
import event_upcoming from '@material-symbols/svg-400/outlined/event_upcoming.svg';
import group from '@material-symbols/svg-400/outlined/group.svg';
import hourglass_top from '@material-symbols/svg-400/outlined/hourglass_top.svg';
import monitoring from '@material-symbols/svg-400/outlined/monitoring.svg';
import savings from '@material-symbols/svg-400/outlined/savings.svg';
import table_view from '@material-symbols/svg-400/outlined/table_view.svg';

// Bundled Material Symbols (Apache-2.0) so icons work on a LAN without internet access.
const ICONS: Record<string, string> = {
  account_balance,
  add,
  alternate_email,
  apartment,
  arrow_back,
  bolt,
  calendar_month,
  cancel,
  check_circle,
  chevron_right,
  close,
  contract,
  dark_mode,
  dashboard,
  download,
  edit_note,
  error,
  fact_check,
  filter_alt_off,
  history,
  inbox,
  light_mode,
  lock_reset,
  logout,
  mail,
  manage_accounts,
  mark_email_unread,
  menu,
  more_vert,
  outgoing_mail,
  payments,
  pending_actions,
  picture_as_pdf,
  pin,
  play_circle,
  receipt_long,
  refresh,
  request_quote,
  schedule,
  schedule_send,
  search,
  sell,
  send,
  storefront,
  tune,
  upload,
  visibility,
  warning,
  account_balance_wallet,
  bar_chart,
  chevron_left,
  csv,
  description,
  domain,
  event_upcoming,
  group,
  hourglass_top,
  monitoring,
  savings,
  table_view,
};

/** Inject once in a top-level component (shell, sign-in pages) before any `<mat-icon svgIcon>` renders. */
@Injectable({ providedIn: 'root' })
export class AppIcons {
  constructor() {
    const registry = inject(MatIconRegistry);
    const sanitizer = inject(DomSanitizer);
    for (const [name, svg] of Object.entries(ICONS)) {
      // Static files from the icon package, never user input.
      registry.addSvgIconLiteral(name, sanitizer.bypassSecurityTrustHtml(svg));
    }
  }
}
