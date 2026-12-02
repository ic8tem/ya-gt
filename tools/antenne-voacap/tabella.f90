! YA-GT - tabelle dei guadagni delle antenne di VOACAP (cartelle itshfbc/antennas/default e samples di voacapl).
! Usa le routine d'antenna di voacapl stesso (antcalc in modalita' area: 360 azimut x 91 elevazioni) per ogni frequenza
! da 2 a 30 MHz. Uso: tabella <cartella itshfbc> <file d'antenna relativo ad antennas, es. default/ccir.017>
! Stampa per ogni frequenza: "F frequenza efficienza" e poi 36 righe (azimut 0, 10, ... 350 gradi) di 91 guadagni in dBi.
program tabella
  use crun_directory
  implicit none
  integer :: iquiet
  common /cQUIET/ iquiet
  integer*2 :: iarray360(360,91,2)
  common /Careaant/ iarray360
  integer :: numants, iats(20)
  character(len=10) :: anttype(20)
  character(len=70) :: antname(20)
  character(len=24) :: antfile(20)
  real :: xfqs(20), xfqe(20), designfreq(20), beammain(20), offazim(20), cond(20), diel(20), array(30,91,20), aeff(30,20)
  common /cantenna/ numants, iats, anttype, antname, xfqs, xfqe, designfreq, antfile, beammain, offazim, cond, diel, array, aeff
  character(len=256) :: root, ant
  character(len=20) :: deck
  character(len=21) :: af
  integer :: ifr, iaz, iel, u
  call get_command_argument(1, root)
  call get_command_argument(2, ant)
  root_directory = trim(root)
  run_directory = trim(root)//'/run'
  iquiet = 1
  deck = 'yagtant.dat'
  af = ant(1:21)
  do ifr = 2, 30
    open(newunit=u, file=trim(run_directory)//'/'//trim(deck), status='replace')
    write(u, '(a)') 'AREA      '
    write(u, '(a,f6.3,10f6.3)') 'FREQUENCY $', real(ifr), (0.0, iel = 1, 10)
    write(u, '(a,4i5,f10.3,1x,a21,1x,f5.1,f10.4)') 'ANTENNA   ', 1, 1, 2, 30, 0.0, af, 0.0, 0.0
    close(u)
    iarray360 = 0
    aeff = 0
    call antcalc(deck, 'A')
    write(*, '(a,i3,f10.3)') 'F', ifr, aeff(1, 1)
    do iaz = 1, 360, 10
      write(*, '(91f8.2)') (iarray360(iaz, iel, 1) / 100.0, iel = 1, 91)
    end do
  end do
end program tabella
