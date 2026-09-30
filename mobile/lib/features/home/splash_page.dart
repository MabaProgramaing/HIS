import 'package:flutter/material.dart';

/// What shows while the stored session is read off disk and, if it has expired,
/// exchanged for a fresh one. Deliberately bare -- it is visible for a moment.
class SplashPage extends StatelessWidget {
  static const path = '/splash';

  const SplashPage({super.key});

  @override
  Widget build(BuildContext context) {
    return const Scaffold(body: Center(child: CircularProgressIndicator()));
  }
}
