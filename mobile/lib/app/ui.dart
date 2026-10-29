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
import 'package:flutter_svg/flutter_svg.dart';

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

  /// The outline a flagged card is drawn with: the tone, but light enough that it frames the card
  /// rather than boxing it in. The ink itself read as a brown border at card size.
  Color get outline => switch (this) {
        StatusTone.positive => const Color(0xFF7FB3AE),
        StatusTone.warning => const Color(0xFFE2B15C),
        StatusTone.blocked => const Color(0xFFD9867C),
        StatusTone.neutral => const Color(0xFFC5CDCB),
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
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
        decoration: BoxDecoration(
          color: tone.fill,
          borderRadius: BorderRadius.circular(Shape.pillRadius),
        ),
        child: Text(
          label,
          style: Theme.of(context)
              .textTheme
              .labelMedium
              ?.copyWith(color: tone.ink, fontWeight: FontWeight.w600),
        ),
      );
}

/// A person, drawn as their initials -- the one visual every team screen has for each row.
class InitialsAvatar extends StatelessWidget {
  const InitialsAvatar(this.name, {super.key, this.radius = 20});

  final String name;
  final double radius;

  static String initialsOf(String name) {
    final words = name.trim().split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
    if (words.isEmpty) return '?';
    final first = words.first.characters.first;
    final second = words.length > 1 ? words[1].characters.first : '';
    return (first + second).toUpperCase();
  }

  @override
  Widget build(BuildContext context) => CircleAvatar(
        radius: radius,
        backgroundColor: shiftFill,
        child: Text(
          initialsOf(name),
          style: TextStyle(
            color: shiftInk,
            fontWeight: FontWeight.w700,
            fontSize: radius * 0.7,
          ),
        ),
      );
}

/// The hospital's heart-and-cross mark, the same SVG the web modules serve from /brand/.
const _hospitalMarkAsset = 'assets/brand/logo-mark.svg';

/// The exported mark is 54.71 x 49.85.
const _hospitalMarkAspect = 54.71 / 49.85;

/// The app's mark: the hospital's own, set in a white disc.
class BrandMark extends StatelessWidget {
  const BrandMark({super.key, this.size = 96});

  final double size;

  @override
  Widget build(BuildContext context) => Container(
        width: size,
        height: size,
        decoration: BoxDecoration(
          shape: BoxShape.circle,
          color: Theme.of(context).colorScheme.surface,
          boxShadow: const [BoxShadow(color: Color(0x1A12403E), blurRadius: 24, offset: Offset(0, 6))],
        ),
        padding: EdgeInsets.all(size * 0.2),
        child: SvgPicture.asset(_hospitalMarkAsset),
      );
}

/// The full hospital lockup the web shows in its sidebar and on its login page: the mark over the
/// name, "(Mercy)", a sky-blue rule and the hospital's full name. The wordmark is the hospital's
/// name in its own design, so it stays in English in both locales, as it does on the web.
class HospitalLogo extends StatelessWidget {
  const HospitalLogo({super.key, this.markHeight = 72});

  final double markHeight;

  static const _name = Color(0xFF3B82B6);
  static const _rule = Color(0xFF76C0EC);

  @override
  Widget build(BuildContext context) {
    final scale = markHeight / 50;
    final ink = Theme.of(context).colorScheme.onSurface;

    return Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        SvgPicture.asset(
          _hospitalMarkAsset,
          height: markHeight,
          width: markHeight * _hospitalMarkAspect,
          semanticsLabel: 'Al-Rahma (Mercy) Charitable Rehabilitation Hospital',
        ),
        SizedBox(height: 12 * scale),
        ExcludeSemantics(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(
                'Al-Rahma',
                textDirection: TextDirection.ltr,
                style: TextStyle(fontSize: 24 * scale, fontWeight: FontWeight.w700, color: _name, height: 1.15),
              ),
              Text(
                '(Mercy)',
                textDirection: TextDirection.ltr,
                style: TextStyle(fontSize: 14 * scale, color: _name, height: 1.15),
              ),
              Container(
                width: 180 * scale,
                height: 3 * scale,
                margin: EdgeInsets.symmetric(vertical: 5 * scale),
                decoration: BoxDecoration(color: _rule, borderRadius: BorderRadius.circular(2)),
              ),
              Text(
                'Charitable Rehabilitation Hospital',
                textDirection: TextDirection.ltr,
                style: TextStyle(fontSize: 12 * scale, color: ink, height: 1.15),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

/// An icon set in a soft teal square: the mark every tile on the home screen leads with.
class IconBadge extends StatelessWidget {
  const IconBadge(this.icon, {super.key, this.muted = false});

  final IconData icon;
  final bool muted;

  @override
  Widget build(BuildContext context) => Container(
        width: 44,
        height: 44,
        decoration: BoxDecoration(
          color: muted ? StatusTone.neutral.fill : shiftFill,
          borderRadius: BorderRadius.circular(Shape.cellRadius),
        ),
        child: Icon(icon, color: muted ? StatusTone.neutral.ink : shiftInk, size: 22),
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
  Widget build(BuildContext context) => SurfaceCard(
        outline: tone?.outline,
        onTap: onTap,
        child: Padding(padding: Shape.cardPadding, child: child),
      );
}

/// The surface under every card: white, one radius, a hairline and the faint lift. [fill] replaces
/// the white for the cards that carry a state -- the next shift, a warning, a block.
class SurfaceCard extends StatelessWidget {
  const SurfaceCard({super.key, required this.child, this.outline, this.fill, this.onTap});

  final Widget child;
  final Color? outline;
  final Color? fill;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final radius = BorderRadius.circular(Shape.cardRadius);

    return DecoratedBox(
      decoration: BoxDecoration(
        borderRadius: radius,
        boxShadow: fill == null ? cardShadow(theme.brightness) : const [],
      ),
      child: Material(
        color: fill ?? theme.colorScheme.surface,
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(
          borderRadius: radius,
          side: fill != null && outline == null
              ? BorderSide.none
              : BorderSide(
                  color: outline ?? theme.colorScheme.outlineVariant,
                  width: outline == null ? 1 : 1.5,
                ),
        ),
        child: InkWell(onTap: onTap, child: child),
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
  Widget build(BuildContext context) => SurfaceCard(
        onTap: onTap,
        child: ListTile(
          contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
          leading: IconBadge(icon),
          title: Text(label, style: const TextStyle(fontWeight: FontWeight.w600)),
          subtitle: note == null ? null : Text(note!),
          trailing: const Icon(Icons.chevron_right),
        ),
      );
}

/// A square on the home screen's grid: an icon, a name, and one line of what is waiting there.
///
/// [onTap] left null draws the tile dimmed and inert -- the payslip, which has a count and nowhere
/// to open yet. [badge] is a count worth seeing before the tile is read.
class ActionTile extends StatelessWidget {
  const ActionTile({
    super.key,
    required this.icon,
    required this.label,
    this.note,
    this.onTap,
    this.badge,
  });

  final IconData icon;
  final String label;
  final String? note;
  final VoidCallback? onTap;
  final int? badge;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final inert = onTap == null;

    return Opacity(
      opacity: inert ? 0.6 : 1,
      child: SurfaceCard(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  IconBadge(icon, muted: inert),
                  const Spacer(),
                  if (badge != null && badge! > 0)
                    StatusChip(label: '$badge', tone: StatusTone.warning),
                ],
              ),
              const SizedBox(height: Gap.md),
              Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: theme.textTheme.titleSmall?.copyWith(fontWeight: FontWeight.w700),
              ),
              if (note != null) ...[
                const SizedBox(height: 2),
                Text(
                  note!,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  style: theme.textTheme.bodySmall
                      ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

/// Tiles two to a row, each row as tall as its tallest tile.
class TileGrid extends StatelessWidget {
  const TileGrid({super.key, required this.children});

  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Column(
        children: [
          for (var i = 0; i < children.length; i += 2) ...[
            if (i > 0) const SizedBox(height: Gap.md),
            IntrinsicHeight(
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Expanded(child: children[i]),
                  const SizedBox(width: Gap.md),
                  Expanded(child: i + 1 < children.length ? children[i + 1] : const SizedBox()),
                ],
              ),
            ),
          ],
        ],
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
        padding: const EdgeInsets.fromLTRB(24, 72, 24, 24),
        children: [
          const _StateMark(Icons.event_note_outlined),
          const SizedBox(height: Gap.lg),
          Text(
            message,
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.titleMedium,
          ),
        ],
      );
}

/// The soft illustration above an empty or failed screen: one icon in two rings of pale teal.
class _StateMark extends StatelessWidget {
  const _StateMark(this.icon, {this.tone = StatusTone.positive});

  final IconData icon;
  final StatusTone tone;

  @override
  Widget build(BuildContext context) => Center(
        child: Container(
          width: 112,
          height: 112,
          decoration: BoxDecoration(
            shape: BoxShape.circle,
            color: tone.fill.withValues(alpha: 0.45),
          ),
          alignment: Alignment.center,
          child: Container(
            width: 76,
            height: 76,
            decoration: BoxDecoration(shape: BoxShape.circle, color: tone.fill),
            child: Icon(icon, size: 36, color: tone.ink),
          ),
        ),
      );
}

/// What a screen shows while its read is in flight: the shape of the cards about to arrive, so the
/// page does not jump from a spinner in the middle to a list at the top.
class AppSkeleton extends StatefulWidget {
  const AppSkeleton({super.key});

  @override
  State<AppSkeleton> createState() => _AppSkeletonState();
}

class _AppSkeletonState extends State<AppSkeleton> with SingleTickerProviderStateMixin {
  late final _pulse = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 900),
  )..repeat(reverse: true);

  @override
  void dispose() {
    _pulse.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final bar = Theme.of(context).colorScheme.outlineVariant;

    Widget line(double widthFactor, double height) => FractionallySizedBox(
          alignment: AlignmentDirectional.centerStart,
          widthFactor: widthFactor,
          child: Container(
            height: height,
            decoration: BoxDecoration(color: bar, borderRadius: BorderRadius.circular(6)),
          ),
        );

    return FadeTransition(
      opacity: Tween(begin: 0.45, end: 1.0).animate(_pulse),
      child: ListView.separated(
        physics: const NeverScrollableScrollPhysics(),
        padding: Shape.listPadding,
        itemCount: 4,
        separatorBuilder: (_, __) => const SizedBox(height: Gap.md),
        itemBuilder: (_, __) => SurfaceCard(
          child: Padding(
            padding: Shape.cardPadding,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(child: line(0.55, 16)),
                    const SizedBox(width: Gap.lg),
                    SizedBox(width: 64, child: line(1, 22)),
                  ],
                ),
                const SizedBox(height: Gap.md),
                line(0.4, 12),
                const SizedBox(height: Gap.sm),
                line(0.7, 12),
              ],
            ),
          ),
        ),
      ),
    );
  }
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
      padding: const EdgeInsets.fromLTRB(24, 72, 24, 24),
      children: [
        const _StateMark(Icons.cloud_off_outlined, tone: StatusTone.neutral),
        const SizedBox(height: Gap.lg),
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
        loading: () => const AppSkeleton(),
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
