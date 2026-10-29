import 'package:flutter/material.dart';

import '../../app/theme.dart';
import '../../app/ui.dart';
import '../../l10n/app_localizations.dart';

/// What shows while the stored session is read off disk and, if it has expired, exchanged for a
/// fresh one. Visible for a moment, so it is the logo and nothing to read.
class SplashPage extends StatelessWidget {
  static const path = '/splash';

  const SplashPage({super.key});

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context)!;
    final theme = Theme.of(context);

    return Scaffold(
      body: Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const HrLogo(width: 260),
            const SizedBox(height: Gap.sm),
            Text(
              l10n.signInSubtitle,
              style: theme.textTheme.bodyMedium
                  ?.copyWith(color: theme.colorScheme.onSurfaceVariant),
            ),
            const SizedBox(height: 48),
            const SizedBox(
              width: 72,
              child: LinearProgressIndicator(minHeight: 3),
            ),
          ],
        ),
      ),
    );
  }
}
