// Shared entry order for the taskbar and its popups. Legacy paths remain in their original stack.
#pragma once

#include "settings.h"

namespace atrium {

struct FolderStackEntry {
    std::wstring key, name;
    FolderStackGroup group;
};

inline bool IsStackEntry(const std::wstring& key) { return key == L"#stacks" || key.starts_with(L"#stacks:"); }

inline std::vector<FolderStackEntry> FolderStackEntries(const Settings& s)
{
    std::vector<FolderStackEntry> entries;
    if (s.folderStackGroups.empty() || !s.folderStacks.empty() || !s.folderStackFiles.empty())
        entries.push_back({L"#stacks", L"", {L"", s.folderStacks, s.folderStackFiles}});
    for (size_t i = 0; i < s.folderStackGroups.size() && i < 5; ++i) {
        const auto& group = s.folderStackGroups[i];
        entries.push_back({L"#stacks:" + std::to_wstring(i), group.name, group});
    }
    return entries;
}

} // namespace atrium
