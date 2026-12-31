// Read-only export of the exact shared-core visual scene, for neutral glTF.
#include "game_core.hpp"
#include <cmath>
#include <iomanip>
#include <iostream>
#include <set>
#include <string>

int main() {
    const auto& boxes = gamecore::workshop_presentation_boxes();
    if (boxes.size() != 45) return 2;
    std::set<std::string> names;
    std::cout << std::setprecision(17);
    for (const auto& box : boxes) {
        if (box.name.empty() || box.name.find_first_of("\t\r\n") != std::string::npos ||
            !names.insert(box.name).second) return 3;
        const double v[] = {box.center.x, box.center.y, box.center.z,
                            box.size.x, box.size.y, box.size.z};
        for (int i = 0; i < 6; ++i)
            if (!std::isfinite(v[i]) || (i >= 3 && v[i] <= 0)) return 4;
        std::cout << box.name;
        for (double value : v) std::cout << '\t' << value;
        std::cout << '\n';
    }
}
