#include "game_core.hpp"
#include <chrono>
#include <cstdint>
#include <iomanip>
#include <iostream>

using namespace gamecore;

int main(){
  World w;
  Entity p; p.id=1; p.transform.position=Vec3(-2,0,0); w.add_entity(p);
  for(int i=0;i<32;++i) w.add_static_box(Aabb(Vec3(double(i),0,-5),Vec3(double(i)+.25,1,5)));
  constexpr int steps=120000;
  std::uint64_t seq=1;
  const auto start=std::chrono::steady_clock::now();
  for(int i=0;i<steps;++i){
    const double x=((i/120)%2==0)?1.0:-1.0;
    w.enqueue(InputCommand(InputCommand::Type::Move,x,0,0,seq++));
    if((i%900)==0) w.enqueue(InputCommand(InputCommand::Type::Jump,0,0,0,seq++));
    w.step();
  }
  const auto end=std::chrono::steady_clock::now();
  const double seconds=std::chrono::duration<double>(end-start).count();
  const double ns_per_tick=seconds*1e9/steps;
  const double sim_steps_per_second=steps/seconds;
  std::cout << std::fixed << std::setprecision(2)
            << "simulation_steps=" << steps
            << " elapsed_s=" << seconds
            << " ns_per_step=" << ns_per_tick
            << " steps_per_s=" << sim_steps_per_second << "\n";
}
