/// The pieces every screen in this app is built from.
///
/// Before this file each screen carried its own copy: eleven private `_Empty`/`_Error` classes,
/// eight hand-built status chips, four card radii and three inner paddings. None of it was a
/// decision -- it was whatever the last screen happened to use -- and the differences are exactly
/// the kind nobody can name and everybody can see.
library;

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../l10n/app_localizations.dart';
import 'app_nav_bar.dart';
import 'theme.dart';

/// What a row is saying about itself. Four tones, and every screen picks from the same four.
///
/// The split between [warning] and [blocked] is the one worth keeping straight: amber is "this is
/// about to become a problem", red is "you cannot do this now". A licence with days left on it is
/// the first; an expired one is the second.
enum StatusTone { positive, warning, blocked, neutral }

extension on StatusTone {
  Color get ink => switch (this) {
        StatusTone.positive => shiftInk,
        StatusTone.warning => warningInk,
        StatusTone.blocked => unavailableInk,
        StatusTone.neutral => const Color(0xFF4A5654),
      };

  Color get fill => switch (this) {
        StatusTone.positive => shiftFill,
        StatusTone.warning => warningFill,
        StatusTone.blocked => unavailableFill,
        StatusTone.neutral => const Color(0xFFEDF1F0),
      };
}

/// The verdict on a row: approved, awaiting, refused, eligible, blocked.
class StatusChip extends StatelessWidget {
  const StatusChip({super.key, required this.label, required this.tone});

  final String label;
  final StatusTone tone;

  @override
  Widget build(BuildContext context) => Chip(
        label: Text(label),
        visualDensity: VisualDensity.compact,
        materialTapTargetSize: MaterialTapTargetSize.shrinkWrap,
        backgroundColor: tone.fill,
        side: BorderSide(color: tone.ink),
        labelStyle: Theme.of(context).textTheme.labelMedium?.copyWith(color: tone.ink),
      );
}

/// One card, one radius, one padding.
///
/// [tone] draws the outline in that tone's ink rather than the theme's, which is how a flagged row
/// says so before it is read. Left null for the ordinary case -- outlining every card in colour
/// makes none of them stand out.
class AppCard extends StatelessWidget {
  const AppCard({super.key, required this.child, this.tone, this.onTap});

  final Widget child;
  final StatusTone? tone;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final outline = tone?.ink ?? Theme.of(context).colorScheme.outlineVariant;

    return Card(
      margin: EdgeInsets.zero,
      clipBehavior: Clip.antiAlias,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(Shape.cardRadius),
        side: BorderSide(color: outline),
      ),
      child: InkWell(
        onTap: onTap,
        child: Padding(padding: Shape.cardPadding, child: child),
      ),
    );
  }
}

/// A card's title row: a name on the right, a verdict on the left.
class CardHeader extends StatelessWidget {
  const CardHeader({super.key, required this.title, this.trailing});

  final String title;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Row(
        children: [
          Expanded(
            child: Text(
              title,
              style: Theme.of(context)
                  .textTheme
                  .titleMedium
                  ?.copyWith(fontWeight: FontWeight.w700),
            ),
          ),
          if (trailing != null) trailing!,
        ],
      );
}

/// A quieter line under a card's title -- a shift name, a unit, a count of days.
class CardNote extends StatelessWidget {
  const CardNote(this.text, {super.key, this.tone});

  final String text;
  final StatusTone? tone;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Text(
      text,
      style: theme.textTheme.bodySmall
          ?.copyWith(color: tone?.ink ?? theme.colorScheme.onSurfaceVariant),
    );
  }
}

/// A row on the home screen that opens somewhere else.
class AppTile extends StatelessWidget {
  const AppTile({
    super.key,
    required this.icon,
    required this.label,
    required this.onTap,
    this.note,
  });

  final IconData icon;
  final String label;
  final String? note;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Card(
        margin: EdgeInsets.zero,
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(Shape.cardRadius),
          side: BorderSide(color: Theme.of(context).colorScheme.outlineVariant),
        ),
        child: ListTile(
          leading: Icon(icon),
          title: Text(label),
          subtitle: note == null ? null : Text(note!),
          trailing: const Icon(Icons.chevron_right),
          onTap: onTap,
        ),
      );
}

/// A heading over a group of rows, so a long screen reads as three short ones.
class SectionHeading extends StatelessWidget {
  const SectionHeading(this.text, {super.key});

  final String text;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Padding(
      padding: const EdgeInsets.only(top: Gap.xl, bottom: Gap.sm),
      child: Text(
        text,
        style: theme.textTheme.labelLarge?.copyWith(
          color: theme.colorScheme.onSurfaceVariant,
          letterSpacing: 0.4,
        ),
      ),
    );
  }
}

/// Nothing to show, which is usually a fact rather than a fault.
class AppEmpty extends StatelessWidget {
  const AppEmpty(this.message, {super.key});

  final String message;

  @override
  Widget build(BuildContext context) => ListView(
        padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
        children: [
          Text(
            message,
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.titleMedium,
          ),
        ],
      );
}

/// A read that did not come back, said as specifically as the failure allows.
///
/// The three cases are different problems for whoever is holding the phone: no signal, a server
/// that answered with a number, and anything else. Telling them apart is the difference between
/// "try again in the lift" and "tell someone".
class AppFailure extends StatelessWidget {
  const AppFailure({super.key, required this.error, required this.onRetry});

  final Object error;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final status = error is DioException ? (error as DioException).response?.statusCode : null;

    final message = status != null
        ? l10n.loadFailedServer(status)
        : (error is DioException ? l10n.loadFailedOffline : l10n.loadFailed);

    return ListView(
      padding: const EdgeInsets.fromLTRB(24, 80, 24, 24),
      children: [
        Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: Gap.lg),
        Center(child: OutlinedButton(onPressed: onRetry, child: Text(l10n.retry))),
      ],
    );
  }
}

/// A screen built on one async read: the bar, the title, the three states, and pull-to-refresh.
///
/// Thirteen screens repeated this shell before it existed, and a fix to any of them -- the
/// refresh, the failure wording, the bottom padding -- reached only the one it was typed into.
class AsyncScreen<T> extends ConsumerWidget {
  const AsyncScreen({
    super.key,
    required this.title,
    required this.provider,
    required this.builder,
    this.emptyWhen,
    this.emptyMessage,
    this.floatingActionButton,
  });

  final String title;
  final ProviderListenable<AsyncValue<T>> provider;
  final Widget Function(BuildContext context, T value) builder;

  /// When this says the answer is empty, [emptyMessage] is shown instead of the body. Both are
  /// given together or neither is.
  final bool Function(T value)? emptyWhen;
  final String? emptyMessage;

  final Widget? floatingActionButton;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final async = ref.watch(provider);

    return Scaffold(
      appBar: AppBar(title: Text(title)),
      bottomNavigationBar: const AppNavBar(),
      floatingActionButton: floatingActionButton,
      body: async.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, __) => AppFailure(
          error: error,
          onRetry: () => ref.invalidate(provider as ProviderOrFamily),
        ),
        data: (value) => RefreshIndicator(
          onRefresh: () async => ref.invalidate(provider as ProviderOrFamily),
          child: emptyWhen?.call(value) == true
              ? AppEmpty(emptyMessage!)
              : builder(context, value),
        ),
      ),
    );
  }
}

/// The list every screen's body is: cards, one gap between them, one padding around them.
class CardList extends StatelessWidget {
  const CardList({super.key, required this.itemCount, required this.itemBuilder});

  final int itemCount;
  final Widget Function(BuildContext context, int index) itemBuilder;

  @override
  Widget build(BuildContext context) => ListView.separated(
        padding: Shape.listPadding,
        itemCount: itemCount,
        separatorBuilder: (_, __) => const SizedBox(height: Gap.md),
        itemBuilder: itemBuilder,
      );
}

/// The shell every form in this app arrives in: a title, the fields, and a full-width button,
/// clearing the keyboard when one is open.
class FormSheet extends StatelessWidget {
  const FormSheet({super.key, required this.title, required this.children, this.subtitle});

  final String title;
  final String? subtitle;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Padding(
      padding: EdgeInsets.only(
        left: 20,
        right: 20,
        top: 20,
        bottom: MediaQuery.of(context).viewInsets.bottom + 20,
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              title,
              style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
            ),
            if (subtitle != null) ...[
              const SizedBox(height: Gap.xs),
              Text(
                subtitle!,
                style: theme.textTheme.bodyMedium
                    ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
              ),
            ],
            const SizedBox(height: Gap.lg),
            ...children,
          ],
        ),
      ),
    );
  }
}
