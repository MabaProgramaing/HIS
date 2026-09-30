import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../auth/auth_service.dart';

final localeControllerProvider =
    AsyncNotifierProvider<LocaleController, Locale>(LocaleController.new);

/// Arabic is the default and the template the other language is translated from.
/// The choice is remembered per device, so the app does not fall back to Arabic
/// on every launch for someone who picked English.
class LocaleController extends AsyncNotifier<Locale> {
  static const _key = 'locale';
  static const supported = [Locale('ar'), Locale('en')];

  @override
  Future<Locale> build() async {
    final stored = await ref.read(secureStorageProvider).read(key: _key);
    return stored == 'en' ? const Locale('en') : const Locale('ar');
  }

  Future<void> toggle() async {
    final next = state.valueOrNull?.languageCode == 'ar'
        ? const Locale('en')
        : const Locale('ar');
    await ref.read(secureStorageProvider).write(key: _key, value: next.languageCode);
    state = AsyncValue.data(next);
  }
}
