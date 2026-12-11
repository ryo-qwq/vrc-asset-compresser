using System.Collections.Generic;

namespace VrcAssetCompresser.Core
{
    public static class Localization
    {
        private static readonly Dictionary<string, string> Ja = new Dictionary<string, string>
        {
            { "window.title", "VRC Asset Compresser" },
            { "tab.scan", "スキャン & 圧縮" },
            { "tab.restore", "復元 (Restore)" },
            { "tab.settings", "設定" },

            { "scan.scope", "使用中アセットの判定基準" },
            { "scan.scope.active", "現在のシーンの Hierarchy 全体 (推奨)" },
            { "scan.scope.loaded", "開いている全シーンの Hierarchy" },
            { "scan.scope.allScenes", "プロジェクト内の全シーン (.unity)" },
            { "scan.scope.selected", "Hierarchy で選択中のオブジェクトのみ" },

            { "scan.splitMode", "ZIP のまとめ方" },
            { "scan.splitMode.single", "実行ごとに 1 つの ZIP にまとめる" },
            { "scan.splitMode.folder", "フォルダごとに ZIP 分割 (Assets 直下単位)" },

            { "scan.pngMode", "PNG 画像の圧縮モード" },
            { "scan.pngMode.lossless", "無劣化（そのまま圧縮・高速）" },
            { "scan.pngMode.lossy", "PNG 高圧縮（見た目ほぼ劣化なし・大幅削減）" },

            { "scan.maxRes", "PNG 最大解像度の縮小" },
            { "scan.maxRes.original", "元のまま（縮小しない）" },
            { "scan.maxRes.2048", "最大 2048px (4K→2K 縮小)" },
            { "scan.maxRes.1024", "最大 1024px (1K 縮小)" },
            { "scan.maxRes.512", "最大 512px" },

            { "scan.button", "未使用アセットをスキャン" },
            { "scan.infoBanner", "VRChat アップロード破損防止のため、Hierarchy からの間接参照（Material/Texture/Animator/ExpressionMenu/Prefab等）およびコード・シェーダー・Editor/Resources/Plugins 等は自動保護されます。" },
            { "scan.noResult", "「未使用アセットをスキャン」を押すと、安全に圧縮・退避できる候補を一覧表示します。" },
            { "scan.emptyUnused", "圧縮候補となる未使用アセットは見つかりませんでした。" },

            { "scan.summary", "総アセット: {0}件 / 使用中・保護: {1}件 / 圧縮候補: {2}件 ({3})" },
            { "scan.selectedSummary", "チェック済み: {0}件 ({1})" },
            { "scan.viewTree", "ツリー表示" },
            { "scan.viewList", "サイズ順リスト" },
            { "scan.selectAll", "すべて選択" },
            { "scan.selectNone", "選択解除" },
            { "scan.expandAll", "すべて展開" },
            { "scan.collapseAll", "すべて折りたたむ" },
            { "scan.search", "フィルタ (パス/拡張子)" },
            { "scan.extBreakdown", "拡張子別の容量内訳 (上位)" },
            { "scan.archiveButton", "選択したアセットを ZIP 圧縮して退避" },

            { "scan.unsavedWarningTitle", "未保存のシーンがあります" },
            { "scan.unsavedWarningBody", "未保存の変更がある場合、現在の Hierarchy 基準でスキャンされますが、先にシーンを保存することを推奨します。そのまま続行しますか？" },
            { "scan.confirmArchiveTitle", "圧縮・退避の確認" },
            { "scan.confirmArchiveBody", "{0}件 ({1}) のアセットを\n{2}\nへ .meta ごと ZIP 圧縮し、Assets から退避します。\n\n復元タブからワンクリックで元に戻せます。実行しますか？" },
            { "scan.confirmPngSummary", "\n\n【PNG 処理設定】圧縮: {0} / 最大解像度: {1}" },
            { "scan.archiveSuccessTitle", "圧縮完了" },
            { "scan.archiveSuccessBody", "{0}件のアセットを {1} 個の ZIP に圧縮しました。\n元サイズ: {2} → ZIPサイズ: {3}\n節約容量: {4} ({5:0.0}%)" },
            { "scan.archiveSuccessPngStats", "\nPNG 最適化: 高圧縮 {0}件 / 解像度縮小 {1}件" },
            { "scan.archiveFailedTitle", "圧縮エラー" },

            { "restore.refresh", "アーカイブ一覧を再読込" },
            { "restore.openFolder", "保存フォルダを開く" },
            { "restore.empty", "アーカイブはまだありません。({0})" },
            { "restore.infoBanner", "「まるごと復元」またはツリーで選んだ項目だけの「選択項目を復元」をワンクリックで実行できます。元のパスと .meta (GUID) ごと復元されます。" },
            { "restore.restoreAll", "まるごと復元" },
            { "restore.restoreSelected", "選択項目を復元 ({0}件)" },
            { "restore.deleteZip", "ZIP を削除" },
            { "restore.showContents", "中身を見る / 部分復元" },
            { "restore.hideContents", "閉じる" },
            { "restore.archiveMeta", "作成日時: {0} | グループ: {1} | ファイル数: {2}件 | 元: {3} → ZIP: {4} (削減: {5})" },
            { "restore.pngTranscodedBadge", "[PNG高圧縮/縮小を含む — ツールからワンクリックで .png 復元]" },
            { "restore.pngDownscaledBadge", "[PNG縮小済みデータを含む — ワンクリックで復元可能]" },
            { "restore.conflictTitle", "既存ファイルとの衝突を検出" },
            { "restore.conflictBody", "復元先に同名のファイルが {0}件 すでに存在します。\nどう処理しますか？" },
            { "restore.conflictOverwrite", "上書き復元" },
            { "restore.conflictSkip", "既存をスキップして復元" },
            { "restore.cancel", "キャンセル" },
            { "restore.ok", "実行" },
            { "restore.successTitle", "復元完了" },
            { "restore.successBody", "{0}件のアセットを元の場所と .meta ごと復元しました。（スキップ: {1}件）" },
            { "restore.failedTitle", "復元エラー" },
            { "restore.deleteZipConfirmTitle", "アーカイブ ZIP の削除" },
            { "restore.deleteZipConfirmBody", "このアーカイブを削除しますか？削除するとこの ZIP からは復元できなくなります。\n\n{0}" },

            { "settings.general", "基本設定" },
            { "settings.language", "表示言語 (Language)" },
            { "settings.archiveDir", "アーカイブ保存フォルダ (プロジェクトルート基準)" },
            { "settings.compressionLevel", "ZIP 圧縮レベル" },
            { "settings.protectScenes", "他の .unity シーンファイル自体を常に保護" },
            { "settings.deleteEmptyFolders", "退避後に空になったフォルダを整理する (復元時に自動再作成)" },
            { "settings.deleteZipOnFullRestore", "まるごと復元が成功したら元 ZIP を自動削除する" },
            { "settings.warnUnsaved", "未保存シーンがある場合に警告する" },
            { "settings.minSizeKb", "対象にする最小ファイルサイズ (KB, 0=すべて)" },

            { "settings.pngSection", "PNG 圧縮・縮小設定" },
            { "settings.pngQuality", "PNG 高圧縮時の JPEG 品質 (推奨: 90〜95)" },
            { "settings.protectNormalMaps", "Normal Map (法線マップ) は高圧縮せず無劣化で保護する (推奨)" },

            { "settings.exclusions", "ユーザー除外設定 (常に保護)" },
            { "settings.excludedFolders", "除外フォルダ (Assets/...)" },
            { "settings.addFolder", "フォルダを追加" },
            { "settings.excludedExtensions", "除外拡張子 (例: .unitypackage)" },
            { "settings.addExtension", "追加" },
            { "settings.builtinProtection", "組み込みの VRC 破損防止保護ルール (常に有効)" },
            { "settings.builtinFolders", "常時保護フォルダ: " },
            { "settings.builtinExtensions", "常時保護拡張子: " },
            { "settings.reset", "設定を初期化" }
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "window.title", "VRC Asset Compresser" },
            { "tab.scan", "Scan & Archive" },
            { "tab.restore", "Restore" },
            { "tab.settings", "Settings" },

            { "scan.scope", "Used Asset Detection Scope" },
            { "scan.scope.active", "Active Scene Hierarchy (Recommended)" },
            { "scan.scope.loaded", "All Loaded Scenes Hierarchy" },
            { "scan.scope.allScenes", "All Project Scenes (.unity)" },
            { "scan.scope.selected", "Selected Hierarchy Objects Only" },

            { "scan.splitMode", "ZIP Archive Mode" },
            { "scan.splitMode.single", "Single ZIP per run" },
            { "scan.splitMode.folder", "Split ZIP by top-level Assets folder" },

            { "scan.pngMode", "PNG Compression Mode" },
            { "scan.pngMode.lossless", "Lossless (Raw PNG, fastest)" },
            { "scan.pngMode.lossy", "High-Compression PNG (Near-lossless quality, max savings)" },

            { "scan.maxRes", "PNG Max Resolution Downscale" },
            { "scan.maxRes.original", "Original (No resize)" },
            { "scan.maxRes.2048", "Max 2048px (4K -> 2K)" },
            { "scan.maxRes.1024", "Max 1024px (1K)" },
            { "scan.maxRes.512", "Max 512px" },

            { "scan.button", "Scan Unused Assets" },
            { "scan.infoBanner", "To keep VRChat SDK uploads intact, all indirect Hierarchy dependencies (Materials, Textures, Animators, Expression Menus, Prefabs, etc.) plus scripts, shaders, and Editor/Resources/Plugins folders are automatically protected." },
            { "scan.noResult", "Click 'Scan Unused Assets' to preview files that can be safely archived." },
            { "scan.emptyUnused", "No unused candidate assets were found." },

            { "scan.summary", "Total: {0} | Used/Protected: {1} | Candidates: {2} ({3})" },
            { "scan.selectedSummary", "Checked: {0} files ({1})" },
            { "scan.viewTree", "Tree View" },
            { "scan.viewList", "Size List" },
            { "scan.selectAll", "Select All" },
            { "scan.selectNone", "Select None" },
            { "scan.expandAll", "Expand All" },
            { "scan.collapseAll", "Collapse All" },
            { "scan.search", "Filter (path / ext)" },
            { "scan.extBreakdown", "Size Breakdown by Extension (Top)" },
            { "scan.archiveButton", "Compress & Archive Selected Assets" },

            { "scan.unsavedWarningTitle", "Unsaved Scene Changes" },
            { "scan.unsavedWarningBody", "You have unsaved scene changes. Saving first is recommended before archiving. Continue anyway?" },
            { "scan.confirmArchiveTitle", "Confirm Archive" },
            { "scan.confirmArchiveBody", "Compress {0} assets ({1}) with their .meta files into:\n{2}\nand remove originals from Assets?\n\nYou can restore them in one click from the Restore tab." },
            { "scan.confirmPngSummary", "\n\n[PNG Options] Mode: {0} / Max Res: {1}" },
            { "scan.archiveSuccessTitle", "Archive Completed" },
            { "scan.archiveSuccessBody", "Archived {0} assets into {1} ZIP file(s).\nOriginal: {2} -> ZIP: {3}\nSaved: {4} ({5:0.0}%)" },
            { "scan.archiveSuccessPngStats", "\nPNG Optimization: Transcoded {0} / Resized {1}" },
            { "scan.archiveFailedTitle", "Archive Failed" },

            { "restore.refresh", "Refresh Archives" },
            { "restore.openFolder", "Open Archive Folder" },
            { "restore.empty", "No archives found yet. ({0})" },
            { "restore.infoBanner", "Restore an entire archive or only selected files/folders in one click with original paths and .meta (GUID) files intact." },
            { "restore.restoreAll", "Restore All" },
            { "restore.restoreSelected", "Restore Selected ({0})" },
            { "restore.deleteZip", "Delete ZIP" },
            { "restore.showContents", "Inspect / Partial Restore" },
            { "restore.hideContents", "Hide" },
            { "restore.archiveMeta", "Created: {0} | Group: {1} | Files: {2} | Original: {3} -> ZIP: {4} (Saved: {5})" },
            { "restore.pngTranscodedBadge", "[Includes transcoded/resized PNGs — one-click restore reconstructs .png]" },
            { "restore.pngDownscaledBadge", "[Includes downscaled PNGs — one-click restore supported]" },
            { "restore.conflictTitle", "Existing File Conflicts Detected" },
            { "restore.conflictBody", "{0} file(s) already exist at the restore destination.\nHow would you like to proceed?" },
            { "restore.conflictOverwrite", "Overwrite Existing" },
            { "restore.conflictSkip", "Skip Existing" },
            { "restore.cancel", "Cancel" },
            { "restore.ok", "Proceed" },
            { "restore.successTitle", "Restore Completed" },
            { "restore.successBody", "Restored {0} asset(s) with their original paths and .meta files. (Skipped: {1})" },
            { "restore.failedTitle", "Restore Failed" },
            { "restore.deleteZipConfirmTitle", "Delete Archive ZIP" },
            { "restore.deleteZipConfirmBody", "Delete this archive ZIP? You will no longer be able to restore from it.\n\n{0}" },

            { "settings.general", "General" },
            { "settings.language", "UI Language" },
            { "settings.archiveDir", "Archive Folder (relative to project root)" },
            { "settings.compressionLevel", "ZIP Compression Level" },
            { "settings.protectScenes", "Always protect other .unity scene files" },
            { "settings.deleteEmptyFolders", "Clean up empty folders after archiving (auto-recreated on restore)" },
            { "settings.deleteZipOnFullRestore", "Automatically delete ZIP after a full restore succeeds" },
            { "settings.warnUnsaved", "Warn if there are unsaved scene changes" },
            { "settings.minSizeKb", "Minimum file size to include (KB, 0 = all)" },

            { "settings.pngSection", "PNG Compression & Resize Settings" },
            { "settings.pngQuality", "PNG High-Compression JPEG Quality (Recommended: 90-95)" },
            { "settings.protectNormalMaps", "Protect Normal Maps from lossy compression (Recommended)" },

            { "settings.exclusions", "User Exclusions (Always Protected)" },
            { "settings.excludedFolders", "Excluded Folders (Assets/...)" },
            { "settings.addFolder", "Add Folder" },
            { "settings.excludedExtensions", "Excluded Extensions (e.g. .unitypackage)" },
            { "settings.addExtension", "Add" },
            { "settings.builtinProtection", "Built-in VRC Safety Rules (Always Active)" },
            { "settings.builtinFolders", "Protected folders: " },
            { "settings.builtinExtensions", "Protected extensions: " },
            { "settings.reset", "Reset to Defaults" }
        };

        public static string Get(UiLanguage language, string key)
        {
            Dictionary<string, string> table = language == UiLanguage.English ? En : Ja;
            if (table.TryGetValue(key, out string value))
            {
                return value;
            }

            if (En.TryGetValue(key, out string fallback))
            {
                return fallback;
            }

            return key;
        }

        public static string Format(UiLanguage language, string key, params object[] args)
        {
            return string.Format(Get(language, key), args);
        }
    }
}
